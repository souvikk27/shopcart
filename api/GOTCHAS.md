# GOTCHAS

These are the traps most likely to cost time or produce a misleadingly green machine-test solution.

## SQL Server container on ARM

The SQL Server Linux image is architecture-sensitive. On Apple Silicon or ARM Windows, Docker may need emulation and can be slow or fail to start. Check `docker compose logs sqlserver`; use an x64 Docker engine, a hosted SQL Server, or the documented LocalDB/SQLite test fallback when the image is unavailable.

## HTTPS development certificates

The default development workflow uses HTTP to remove certificate setup friction. If HTTPS is required:

```powershell
dotnet dev-certs https --clean
dotnet dev-certs https --trust
```

Trust prompts and container-to-host certificate behavior are separate concerns; do not assume a browser-trusted certificate is trusted inside a container.

## WebSockets and CORS

SignalR browser clients need an explicit origin, `AllowCredentials`, and WebSocket support. `AllowAnyOrigin()` cannot be combined safely with credentials and is the wildcard trap: it is invalid for credentialed requests and too permissive for a real deployment.

## `EnableRetryOnFailure` and user transactions

Once EF retries are enabled, a manually started transaction must be executed through `Database.CreateExecutionStrategy().ExecuteAsync(...)`. Otherwise a transient failure can leave the strategy unable to replay the whole unit of work. Keep the transaction delegate idempotent.

## `DateTimeOffset` versus SQL Server `datetimeoffset`

Persist UTC instants as `DateTimeOffset` and normalize inputs at the boundary. Avoid mixing local `DateTime` values with UTC values; comparisons and test data become environment-dependent.

## DbContext lifetime hazards

`DbContext` is scoped and not thread-safe. Do not capture it in a singleton, a hub, or a background worker. Resolve a fresh context through `IDbContextFactory<AppDbContext>` for hub/background work, and flow cancellation through every async call.

## JWT clock skew

Clock skew is deliberate and small. Large skew makes expired access tokens usable longer than expected; zero skew makes minor host clock drift look like random authentication failure. Keep hosts time-synchronized and test expiry with `TimeProvider`.

## Rowversion versus PostgreSQL `xmin`

SQL Server `rowversion` is a generated binary concurrency token and is not a timestamp. PostgreSQL `xmin` is a system column with provider-specific mapping and lifecycle semantics. Do not copy `IsRowVersion()` into Npgsql code and assume it means the same thing; verify the Npgsql mapping before enabling that provider.

## Anonymous rate-limit partitions

An anonymous request has no `sub`. Use a stable IP partition key and a non-null fallback such as `anonymous:<remote-ip>`. A null key can throw or accidentally put all anonymous callers into an unintended bucket.

## Serilog bootstrap conflicts

`UseSerilog()` can replace the normal host logger. If bootstrap logging is also configured, avoid registering two request logging middleware components or two sinks that emit duplicate request summaries. Keep one summary event per request and redact credentials/tokens.

## Startup migrations

Development startup migration is convenient for a test. It is deliberately guarded from production because concurrent API instances can race during deployment. Use a controlled migration step in production.

## Idempotency races

The read-before-write check is not a lock. The unique `(key, user, route)` index is the authority: when two requests race, one wins and the loser must translate the unique violation to a conflict rather than a 500. A database transaction cannot make an external side effect magically idempotent; use an outbox when that guarantee matters.

## SignalR after commit

Sending a notification inside a transaction can announce data that later rolls back. Sending after commit creates a dual-write gap if the process dies between save and send. This slice accepts at-most-once delivery and clients refetch on reconnect; add an outbox for stronger guarantees.

## Testcontainers without Docker

The integration fixture checks Docker availability and prints a clear message before returning from Docker-dependent tests. This keeps `dotnet test` usable on a laptop without Docker, but it is not proof that the SQL Server path passed. Run the suite with Docker in CI.

