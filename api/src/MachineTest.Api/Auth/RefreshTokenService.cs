using System.Security.Cryptography;
using System.Text;
using MachineTest.Api.Data;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Auth;

public sealed record AuthTokens(AccessToken AccessToken, string RefreshToken, DateTimeOffset RefreshExpiresAtUtc);

public interface IRefreshTokenService
{
    Task<AuthTokens> IssueAsync(User user, IEnumerable<string> roles, CancellationToken cancellationToken);
    Task<AuthTokens?> RotateAsync(string rawToken, CancellationToken cancellationToken);
    Task RevokeFamilyAsync(string rawToken, CancellationToken cancellationToken);
}

public sealed class RefreshTokenService(AppDbContext dbContext, ITokenService tokenService, UserManager<User> userManager, TimeProvider timeProvider) : IRefreshTokenService
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan ConcurrentRefreshGrace = TimeSpan.FromSeconds(30);

    public Task<AuthTokens> IssueAsync(User user, IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        return IssueInternalAsync(user, Guid.NewGuid().ToString("D"), roles, cancellationToken);
    }

    public async Task<AuthTokens?> RotateAsync(string rawToken, CancellationToken cancellationToken)
    {
        string hash = Hash(rawToken);
        RefreshToken? existing = await dbContext.Set<RefreshToken>().SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        if (existing.RevokedAtUtc is not null)
        {
            // Two tabs (or a reload racing a background refresh) can present the same cookie at once.
            // If this token was rotated moments ago, the other request already set the new cookie in the
            // shared browser jar: reject this one without treating it as theft, and the client retries once.
            if (existing.ReplacedByTokenHash is not null && existing.RevokedAtUtc > timeProvider.GetUtcNow() - ConcurrentRefreshGrace)
            {
                return null;
            }

            // TRADE-OFF: revoke the entire family on reuse instead of only rejecting one token.
            // This prevents a stolen refresh token from continuing to mint sessions after legitimate rotation.
            await RevokeFamilyByIdAsync(existing.FamilyId, cancellationToken);
            return null;
        }

        if (existing.ExpiresAtUtc <= timeProvider.GetUtcNow())
        {
            return null;
        }

        // Roles are re-read on every refresh, so a promotion, demotion or deactivation applies
        // within one access-token lifetime instead of being frozen into the refresh family.
        User? user = await userManager.FindByIdAsync(existing.UserId);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            await RevokeFamilyByIdAsync(existing.FamilyId, cancellationToken);
            return null;
        }

        IList<string> roles = await userManager.GetRolesAsync(user);
        existing.RevokedAtUtc = timeProvider.GetUtcNow();
        AuthTokens replacement = await IssueInternalAsync(user, existing.FamilyId, roles, cancellationToken);
        existing.ReplacedByTokenHash = Hash(replacement.RefreshToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return replacement;
    }

    public async Task RevokeFamilyAsync(string rawToken, CancellationToken cancellationToken)
    {
        string hash = Hash(rawToken);
        RefreshToken? existing = await dbContext.Set<RefreshToken>().SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is not null)
        {
            await RevokeFamilyByIdAsync(existing.FamilyId, cancellationToken);
        }
    }

    private Task<int> RevokeFamilyByIdAsync(string familyId, CancellationToken cancellationToken)
    {
        return dbContext.Set<RefreshToken>()
            .Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(token => token.RevokedAtUtc, timeProvider.GetUtcNow()), cancellationToken);
    }

    private async Task<AuthTokens> IssueInternalAsync(User user, string familyId, IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        string userId = user.Id.ToString("D");
        string raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        RefreshToken refresh = new()
        {
            TokenHash = Hash(raw),
            FamilyId = familyId,
            UserId = userId,
            TenantId = user.TenantId,
            ExpiresAtUtc = timeProvider.GetUtcNow().Add(Lifetime)
        };
        dbContext.Set<RefreshToken>().Add(refresh);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new AuthTokens(tokenService.CreateAccessToken(userId, user.TenantId, roles, user.UserName), raw, refresh.ExpiresAtUtc);
    }

    private static string Hash(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
