using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MachineTest.Api.Common.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MachineTest.Api.Auth;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAtUtc);

public interface ITokenService
{
    AccessToken CreateAccessToken(string userId, string tenantId, IEnumerable<string> roles, string? userName = null);
}

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : ITokenService
{
    public AccessToken CreateAccessToken(string userId, string tenantId, IEnumerable<string> roles, string? userName = null)
    {
        JwtOptions jwt = options.Value;
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset expires = now.AddMinutes(jwt.AccessTokenMinutes);
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, userId),
            new("tenant_id", tenantId),
            .. userName is null ? Array.Empty<Claim>() : [new Claim("name", userName)],
            .. roles.Select(role => new Claim(ClaimTypes.Role, role))
        ];
        SigningCredentials credentials = new(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            SecurityAlgorithms.HmacSha256);
        JwtSecurityToken token = new(jwt.Issuer, jwt.Audience, claims, now.UtcDateTime, expires.UtcDateTime, credentials);
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
