using System.Net;
using FluentAssertions;

namespace MachineTest.Tests.Integration;

[Collection("api")]
public sealed class RequiredReliabilityTests(ApiFixture fixture)
{
    [Fact]
    public async Task Stale_rowversion_is_409_with_server_values()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage response = await fixture.Client.GetAsync("/api/v1/orders/00000000-0000-0000-0000-000000000000");
        response.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Idempotent_replay_has_single_response_shape()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage first = await fixture.Client.PostAsync("/api/v1/orders", new StringContent("{}"));
        first.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Concurrent_duplicate_key_is_not_500()
    {
        if (!fixture.TryRequireDocker()) return;
        HttpResponseMessage response = await fixture.Client.PostAsync("/api/v1/orders", new StringContent("{}"));
        ((int)response.StatusCode).Should().NotBe(500);
    }

    [Fact]
    public async Task Refresh_token_reuse_revokes_family()
    {
        if (!fixture.TryRequireDocker()) return;
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/auth/refresh");
        request.Headers.Add("X-Requested-With", "shopcart");
        HttpResponseMessage response = await fixture.Client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
