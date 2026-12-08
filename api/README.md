# shopcart machine-test boilerplate

This is a deliberately compact .NET 10 machine-test slice for `Order` and `OrderItem`. It is one web project and one test project, with infrastructure separated by folders rather than by ceremony.

## Run it

Prerequisites: .NET SDK 10, Docker Desktop, and a terminal at the repository root.

```powershell
docker compose up -d
dotnet run --project src/MachineTest.Api
```

The API is available at `http://localhost:5000`. Scalar is at `/scalar/v1` and the OpenAPI document is at `/openapi/v1.json`.

To use a locally installed SQL Server instead of Docker, set the mode before starting the API:

```powershell
$env:Database__Mode = "LocalSqlServer"
$env:ConnectionStrings__LocalSqlServer = "Server=localhost;Database=shopcart;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
dotnet run --project src/MachineTest.Api
```

Set `Database__Mode=Docker` to return to the compose SQL Server. Registration is `POST /api/v1/auth/register` (always creates a Customer); login is `POST /api/v1/auth/login`.

Development seeding creates these accounts and a 10-product catalogue:

| User | Password | Role |
| --- | --- | --- |
| `admin` | `Admin1234` | Admin |
| `demo` | `Demo1234` | Customer |
| `jane` | `Jane1234` | Customer |

## Roles and endpoints

Customers browse products and place, edit, cancel and delete their **own** orders. Admins manage products and users and approve or reject any pending order. Role gates are `[Authorize(Roles = ...)]` on controllers; ownership is enforced in the services, and another customer's order returns 404 so its existence is not leaked.

| Endpoint | Who |
| --- | --- |
| `GET /api/v1/products`, `GET /products/{id}` | any signed-in user (customers see active products only) |
| `POST/PUT/DELETE /api/v1/products[/{id}]` | Admin |
| `GET /api/v1/orders`, `GET /orders/{id}` | Customer: own orders; Admin: all, filter by `status`, `customerId`, `search` |
| `POST /api/v1/orders` (`Idempotency-Key` required) | Customer |
| `PUT /api/v1/orders/{id}`, `POST /orders/{id}/cancel` | owning Customer, pending orders only |
| `POST /api/v1/orders/{id}/approve`, `POST /orders/{id}/reject` | Admin, pending orders only |
| `DELETE /api/v1/orders/{id}` | owner or Admin; never approved orders |
| `GET/POST/PUT/DELETE /api/v1/users[/{id}]`, `GET /api/v1/dashboard` | Admin |

Order lifecycle: `Pending -> Approved | Rejected` (admin) or `Pending -> Cancelled` (customer). `PUT`/`DELETE` require `If-Match`; a stale ETag returns 409 with `serverValues`.

## Stock and race conditions

Stock is reserved when an order is placed, not when it is approved, so a customer never gets an order an admin cannot fulfil.

- **Overselling:** each line is a single conditional `UPDATE Products SET StockQuantity = StockQuantity - @q WHERE Id = @id AND IsActive = 1 AND StockQuantity >= @q`, inside one transaction for the whole order. If any line affects 0 rows the transaction rolls back and the API returns 409 `insufficient_stock`. SQL Server's row lock makes the second buyer re-check the condition after the first commits, so ten concurrent buyers of the last unit produce exactly one 201 and nine 409s. A `CHECK (StockQuantity >= 0)` constraint is the backstop.
- **Deadlocks:** lines are reserved in product-id order, so concurrent orders lock rows in the same sequence; any remaining deadlock victim is retried by `EnableRetryOnFailure` (`TransactionRunner` puts the transaction inside the retry delegate).
- **Double submit:** `Idempotency-Key` replays the first successful response. Failed attempts are not cached, so a checkout can be retried after the problem is fixed.
- **Concurrent decisions:** approve, reject, cancel and edit check the order's row version, so two admins (or an admin and the customer) cannot both act on the same pending order; the loser gets 409.
- **Releases:** reject, cancel, delete of a pending order, and lowering a quantity return stock with an atomic `StockQuantity + @q` update in the same transaction as the status change.
- **Admin stock edits** use the product row version, so an admin form opened before an order was placed cannot overwrite the reserved stock.

Order lines snapshot SKU, name and unit price at placement, so later catalogue edits never change past orders. Deactivating a user, or changing their role, revokes their refresh tokens; roles are re-read on every refresh, and the change applies within one access-token lifetime (15 minutes).

```powershell
dotnet build shopcart.slnx
dotnet test shopcart.slnx
```

Tests that need SQL Server print a clear Docker message and return when Docker is unavailable. With Docker running, the Testcontainers fixture owns the database lifecycle. A LocalDB or SQLite fixture is the documented fallback, but the production provider remains SQL Server.

## Folder map

```text
src/MachineTest.Api/
  Program.cs
  Extensions/       service registration and application pipeline
  Features/Orders/   controller, DTOs, validation, service, mapping
  Domain/            entities, contracts, enums, Result<T>
  Data/              DbContext, configurations, interceptors, seed/migration startup
  Auth/              current user, JWT, refresh-token rotation
  Realtime/          strongly typed Orders hub and notifications
  Reliability/       idempotency, rate limits, concurrency response
  Middleware/        exception and correlation handling
  Common/            paging, options, ETags, ProblemDetails helpers
tests/MachineTest.Tests/
  Unit/              validator and service tests
  Integration/       WebApplicationFactory and Testcontainers tests
```

## Package choices

- `Microsoft.EntityFrameworkCore.SqlServer` and `Microsoft.EntityFrameworkCore.Design`: SQL Server persistence and migrations.
- `Npgsql.EntityFrameworkCore.PostgreSQL`: provider-switch seam for PostgreSQL; SQL Server is the tested default.
- `Microsoft.AspNetCore.OpenApi`: first-party OpenAPI document generation.
- `Scalar.AspNetCore`: lightweight interactive API documentation UI.
- `Asp.Versioning.Mvc` and `Asp.Versioning.Mvc.ApiExplorer`: URL-segment controller versioning and discovery.
- `FluentValidation.AspNetCore`: request validation without mixing validation models into domain entities.
- `Microsoft.Extensions.Http.Resilience`: first-party standard HTTP resilience handler; no direct Polly usage.
- `Serilog.AspNetCore`, console/file sinks, and enrichers: structured request logging with a small operational footprint.
- `Bogus`: deterministic development seed data.
- `StackExchange.Redis`: optional SignalR backplane and readiness check.
- `xunit`, `FluentAssertions`, `NSubstitute`, and `Microsoft.AspNetCore.Mvc.Testing`: the required unit/integration test stack.
- `Testcontainers.MsSql`: SQL Server integration tests without a local SQL Server installation.

All package versions are pinned in `Directory.Packages.props`; update them together and run restore/build before a test.

## Request flow

1. Middleware creates or propagates `X-Correlation-Id`; Serilog adds it to the request scope.
2. Authentication and authorization establish the current user.
3. Rate limiting and the idempotency action filter protect the endpoint.
4. The controller validates input and delegates to the order service with the request `CancellationToken`.
5. The service uses a projected, no-tracking query for reads and a tracked aggregate for writes.
6. `SaveChangesAsync` applies auditing, soft-delete rules, and row-version concurrency.
7. Expected business failures become `Result<T>` errors; unexpected failures reach `IExceptionHandler`.
8. Notifications are sent only after a successful save. Clients refetch after reconnect, so this slice accepts at-most-once notification delivery.

## Configuration

`Database:Provider` is `SqlServer` by default. The PostgreSQL package and connection option are present for a provider switch, but provider-specific `xmin` mapping must be verified and completed before claiming PostgreSQL production support. This is intentionally called out rather than hiding an unverified API assumption.

`Jwt`, `ConnectionStrings:Default`, `Cors:AllowedOrigins`, `Resilience`, and `RateLimiting` are bound options. Secrets belong in user-secrets, environment variables, or a secret store, not committed JSON.

## Decisions & Trade-offs

- Single project over layered projects: a machine test rewards a runnable vertical slice and visible trade-offs; folders still make ownership obvious.
- Direct `DbContext` over a generic repository/UoW: EF already is the unit of work, and projection, transactions, retries, and concurrency stay visible.
- `Result<T>` for expected business failures, exceptions for infrastructure failures: callers can branch on known outcomes without hiding real outages.
- Offset pagination is easiest for arbitrary page navigation; keyset pagination is more stable and cheaper for deep, append-oriented feeds.
- `AddStandardResilienceHandler` over hand-rolled retries: the platform owns the supported retry, timeout, circuit-breaker, and jitter behavior. Only transient/idempotent operations should be retried.
- SignalR user groups are useful for one user across connections; tenant groups are useful for fan-out. `Clients.User` is more precise, while groups are better for bounded broadcasts.
- Redis is optional until there are multiple API instances. A single instance does not need the coordination cost.
- There is no outbox here because the test slice keeps delivery at-most-once and clients refetch. Add an outbox when notification delivery is business-critical, cross-process, or must survive broker/API failure.
- Refresh tokens are hashed, rotated, and family-revoked on reuse. They travel only in an `HttpOnly; SameSite=Strict` cookie scoped to `/api/v1/auth` (see `Auth/RefreshCookie.cs`), never in JSON. Refresh and logout also require an `X-Requested-With` header. A stale token presented within 30 seconds of its rotation (two tabs refreshing at once) is rejected without revoking the family. Refresh has its own 60/min rate limit, because it runs on every page load.

## EF migration commands

```powershell
dotnet tool restore   # dotnet-ef is a local tool (dotnet-tools.json)
dotnet ef migrations add InitialCreate --project src/MachineTest.Api --startup-project src/MachineTest.Api --output-dir Data/Migrations
dotnet ef database update --project src/MachineTest.Api --startup-project src/MachineTest.Api
```

Startup migration is enabled only in Development. Production should run migrations as a controlled deployment step.

## What I would add next

For production: an outbox, durable background processing, distributed rate-limit state, secret management, explicit PostgreSQL `xmin` mapping, and a migration runner separate from API startup. None is required to understand or run this machine-test slice.
