# CHEATSHEET

## EF migrations

```powershell
dotnet ef migrations add InitialCreate --project src/MachineTest.Api --startup-project src/MachineTest.Api --output-dir Data/Migrations
dotnet ef database update --project src/MachineTest.Api --startup-project src/MachineTest.Api
dotnet ef migrations script --project src/MachineTest.Api --startup-project src/MachineTest.Api
```

## Database mode

```powershell
$env:Database__Mode = "LocalSqlServer"
$env:ConnectionStrings__LocalSqlServer = "Server=localhost;Database=shopcart;Trusted_Connection=True;TrustServerCertificate=True"
dotnet run --project src/MachineTest.Api
```

Use `Database__Mode=Docker` for `docker compose` SQL Server. The selection is made once during DI composition.

## Add an entity end-to-end

1. Add the domain entity and interfaces in `Domain/`.
2. Add `IEntityTypeConfiguration<TEntity>` in `Data/Configurations/`; configure keys, lengths, indexes, soft-delete filter, and concurrency token there.
3. Add the `DbSet` only when it improves discoverability; assembly scanning applies the configuration.
4. Add DTOs, a whitelist sort/filter path, service methods returning `Result<T>`, and FluentValidation rules.
5. Project reads to DTOs with `AsNoTracking()`; never return an EF entity.
6. Add controller routes, authorization, ETag/concurrency handling, and one unit/integration proving test.
7. Create a migration and deterministic seed data if the entity needs demo data.

## Add an endpoint

```csharp
[HttpGet("{id:guid}")]
public async Task<ActionResult<OrderDto>> Get(Guid id, CancellationToken cancellationToken)
{
    var result = await service.GetAsync(id, cancellationToken);
    return result.IsSuccess ? Ok(result.Value) : result.ToActionResult();
}
```

Checklist: versioned route, authorization, validator if there is a body, cancellation token, result-to-ProblemDetails mapping, structured log context, integration test, and an explicit rate-limit/idempotency decision.

## DI patterns

```csharp
services.AddScoped<IOrderService, OrderService>();
services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
services.AddPooledDbContextFactory<AppDbContext>((sp, options) =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
```

Use scoped contexts for HTTP requests and a factory for hubs/background work. Do not register a context or a request-scoped dependency as singleton.

## Paging and LINQ shapes

```csharp
var page = await query
    .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
    .Skip(request.Offset)
    .Take(request.PageSize)
    .Select(x => new OrderDto(x.Id, x.Total, x.Version))
    .ToListAsync(cancellationToken);
```

```csharp
var next = await query
    .Where(x => x.CreatedAtUtc < cursor.CreatedAtUtc
        || (x.CreatedAtUtc == cursor.CreatedAtUtc && x.Id < cursor.Id))
    .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
    .Take(request.PageSize)
    .Select(x => new OrderDto(x.Id, x.Total, x.Version))
    .ToListAsync(cancellationToken);
```

Offset supports “go to page N”; keyset avoids deep-skip cost and duplicate/missing rows while new records arrive. Always whitelist sort columns and directions.

## Resilience options

```csharp
services.AddHttpClient<IInventoryClient, InventoryClient>(client =>
    client.BaseAddress = new Uri(configuration["Inventory:BaseUrl"]!))
    .AddStandardResilienceHandler(options =>
    {
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
    });
```

The standard handler owns retry, timeout, circuit breaker, and jitter. Retry transient failures and idempotent reads; never blindly retry a non-idempotent write.

## Serilog overrides

```powershell
$env:Serilog__MinimumLevel__Default = "Information"
$env:Serilog__MinimumLevel__Override__Microsoft = "Warning"
dotnet run --project src/MachineTest.Api
```

Keep tokens, passwords, refresh tokens, and full request bodies out of logs. Correlation ID and trace ID are safe operational fields.

## Integration test template

```csharp
[Collection("api")]
public sealed class NewEndpointTests(ApiFixture fixture)
{
    [Fact]
    public async Task Endpoint_returns_expected_contract()
    {
        if (!fixture.TryRequireDocker())
        {
            return;
        }

        using var client = fixture.CreateAuthenticatedClient();
        using var response = await client.GetAsync("/api/v1/orders");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
```

The shared fixture supplies an authenticated client and token helper. Docker-backed tests should run in CI; the local fallback message is intentionally explicit.

## ETag workflow

```http
GET /api/v1/orders/00000000-0000-0000-0000-000000000001 HTTP/1.1
If-None-Match: "AQID"
```

Send the returned ETag as `If-Match` on update. A stale token maps to 409 and includes current server values so the client can re-apply its edit.

## SignalR browser smoke test

```html
<script src="https://cdn.jsdelivr.net/npm/@microsoft/signalr@8.0.7/dist/browser/signalr.min.js"></script>
<script>
const connection = new signalR.HubConnectionBuilder()
  .withUrl("http://localhost:5000/hubs/orders", { accessTokenFactory: () => accessToken })
  .withAutomaticReconnect([0, 2000, 10000, 30000])
  .build();
connection.on("OrderChanged", message => console.log(message));
connection.start().catch(console.error);
</script>
```
