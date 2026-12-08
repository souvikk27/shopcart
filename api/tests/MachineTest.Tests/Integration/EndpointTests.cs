using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MachineTest.Api.Features.Auth;
using MachineTest.Api.Features.Orders;

namespace MachineTest.Tests.Integration;

[Collection("api")]
public sealed class EndpointTests(ApiFixture fixture)
{
    [Fact]
    public async Task Unauthorized_write_returns_problem_details()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage response = await fixture.Client.PostAsJsonAsync("/api/v1/orders", new PlaceOrderRequest([new(Guid.NewGuid(), 1)]));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("unauthorized");
    }

    [Fact]
    public async Task Auth_rate_limit_returns_429_with_retry_after()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage? last = null;
        for (int index = 0; index < 6; index++)
        {
            last = await fixture.Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("wrong", "wrong"));
        }

        last!.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        last.Headers.RetryAfter.Should().NotBeNull();
    }

    [Fact]
    public async Task Login_returns_access_and_refresh_tokens()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage response = await fixture.Client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("demo", "Demo1234"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        LoginResponse? body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        body.Should().NotBeNull();
        body!.AccessToken.Should().NotBeNullOrWhiteSpace();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("refreshToken");
        string cookie = response.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("shopcart_refresh=", StringComparison.Ordinal));
        cookie.Should().ContainEquivalentOf("httponly").And.ContainEquivalentOf("samesite=strict").And.ContainEquivalentOf("path=/api/v1/auth");
    }
}
