# Shopcart — Blazor Server UI

A Blazor Server (.NET 10) version of the React UI in `ui/`: the same screens, the same roles and the same stylesheet,
calling the same API in `api/`.

## Run

1. Start the API (`api/`, profile `LocalSqlExpress`) on http://localhost:5000.
2. Start this app:

   ```
   dotnet run --project blazor/src/Shopcart.Blazor
   ```

3. Open http://localhost:5080 and sign in. The development accounts are the same: `admin` / `Admin1234`,
   `demo` / `Demo1234` and `jane` / `Jane1234`.

Tests: `dotnet test blazor/Shopcart.Blazor.slnx`.

The API's address is `Api:BaseUrl` in `appsettings.json`.

## How it maps to the React UI

| React | Blazor |
| --- | --- |
| `styles.css` (Tailwind build) | `wwwroot/app.css`, copied from `ui/dist/assets/index-*.css`. Rebuild the UI and copy it again after CSS changes. |
| lucide-react icons | `Components/Shared/Icon.razor`, generated from the same lucide package |
| TanStack Query + `api/*.ts` | `Api/ApiClient.cs` (one generic client) and `Api/ApiModels.cs` |
| `useSearchParams` list state | `[SupplyParameterFromQuery]` + `State/QueryNavigation.cs` |
| Cart context | `State/CartState.cs`, one per browser tab (circuit) |
| SignalR hook | `State/LiveUpdates.cs`; pages inherit `LivePage` to reload on order events |
| `window.confirm`, zod forms | JS `confirm`, DataAnnotations models on `EditForm` |

## Authentication

The browser only holds this app's HttpOnly cookie, `shopcart_session`. It contains an opaque session id plus the
user's display name and roles. The API's access token and refresh cookie stay on the server in `Auth/SessionStore.cs`.

- The store refreshes the access token a minute before it expires.
- On a 401 it refreshes once and retries.
- It allows only one refresh per session at a time, because the API rotates the refresh token on every refresh.

Sign-in and registration are static server-rendered forms, because only a normal HTTP request can set the cookie.
Every other page is interactive over the Blazor circuit.

Limits:

- Sessions are held in memory, so restarting this app signs everyone out. Replace the dictionary with
  `IDistributedCache` to survive restarts or to run more than one instance.
- The API rate-limits logins by IP address. Every login now arrives from this server, so all users share one budget.
