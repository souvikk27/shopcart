# Shopcart MVC

An ASP.NET Core MVC front end (controllers and Razor views) for the Shopcart API. It has the same screens and features as the React (`ui/`) and Blazor (`blazor/`) apps, and its own stylesheet with no CSS framework.

## Run

The API must be running on http://localhost:5000 (`Api:BaseUrl` in `appsettings.json`).

```
dotnet run --project src/Shopcart.Mvc --launch-profile http   # http://localhost:5090
dotnet test Shopcart.Mvc.slnx
```

Development users: `admin` / `Admin1234`, `demo` / `Demo1234`, `jane` / `Jane1234`.

## How it works

- **Sign-in:** the browser holds only the `shopcart_mvc_session` cookie. The API's access and refresh tokens stay on the server (`Auth/SessionStore.cs`) and are refreshed on a 401.
- **State in the URL:** filters, sort and page live in the query string. Dialogs open with `?new=true` or `?edit={id}`, and forms use post/redirect/get.
- **Edits:** the API's ETag is sent as If-Match. A conflict shows the latest data, with an option to reload it.
- **Ordering:** the cart lives on the server, per session (`Infrastructure/CartStore.cs`). Checkout sends an Idempotency-Key header.
- **Live updates:** `/live` relays the API's SignalR order events to the browser as server-sent events. `wwwroot/site.js` then reloads the page content in place.
- **JavaScript is optional:** `site.js` adds filtering as you type, confirm prompts, closing dialogs with Escape, and live updates. The pages work without it.

Carts and sessions are kept in memory, so restarting the app signs everyone out.
