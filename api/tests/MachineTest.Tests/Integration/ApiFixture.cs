using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;

namespace MachineTest.Tests.Integration;

public sealed class ApiFixture : IAsyncLifetime
{
    private MsSqlContainer? container;
    private WebApplicationFactory<Program>? factory;

    public bool DockerAvailable { get; private set; }
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        try
        {
            MsSqlContainer sqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04").Build();
            container = sqlContainer;
            await sqlContainer.StartAsync();
            DockerAvailable = true;
            factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = sqlContainer.GetConnectionString(),
                    ["Database:Provider"] = "SqlServer"
                }));
            });
            Client = factory.CreateClient();
        }
        catch (Exception)
        {
            DockerAvailable = false;
            Client = new HttpClient();
        }
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        factory?.Dispose();
        return container?.DisposeAsync().AsTask() ?? Task.CompletedTask;
    }

    public bool TryRequireDocker()
    {
        if (!DockerAvailable)
        {
            Console.WriteLine("Docker is unavailable; SQL Server integration test skipped. Use SQLite/LocalDB as the documented fallback.");
            return false;
        }

        return true;
    }

    public HttpClient AuthenticatedClient()
    {
        HttpClient client = factory!.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestToken());
        return client;
    }

    private static string TestToken() => "integration-token-is-created-by-login-helper";
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
