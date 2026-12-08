# Gotchas

- Sign-in and registration must stay static server-rendered (`[ExcludeFromInteractiveRouting]`). Setting a cookie needs a real HTTP response; an interactive component has no usable `HttpContext`.
- `[SupplyParameterFromForm]` properties must not have initializers (analyzer BL0008). Make them nullable and set `Input ??= new()` in `OnInitialized`.
- `HttpContext` is only available during prerender/static render. Read anything you need from it (such as the `tz` cookie) in `App.razor` and pass it down as a parameter.
- Pages render twice: once prerendered, then again when the circuit connects. Subscribe to events (`LiveUpdates.Changed`) in `OnAfterRender(firstRender)`, not `OnInitialized`, and always unsubscribe in `Dispose`.
- Events from SignalR arrive on a background thread. Wrap the handler in `InvokeAsync(...)` before touching component state or calling `StateHasChanged`.
- The API rotates the refresh token on every use. `SessionStore` serialises refreshes per session; bypassing it with a parallel refresh revokes the whole token family and signs the user out.
- Sessions and carts are in memory. Restarting the app signs everyone out, and a page reload (new circuit) empties the cart. Running more than one instance needs a shared store and sticky sessions.
- All logins reach the API from this server's IP, so they share the API's per-IP login rate limit.
- The `HttpClient` has `UseCookies = false` on purpose. A shared cookie container would mix up different users' refresh cookies; `ApiClient` attaches them by hand.
- `wwwroot/app.css` is a built copy of the React stylesheet. Edit `ui/src/styles.css` and copy the build output; edits made only here are lost on the next copy.
- Inside Razor attributes, a C# string with double quotes needs a single-quoted attribute: `Label='@("text")'`.
- A form model class called `EditForm` clashes with the `<EditForm>` component. Name it something else (`UserForm`).
- In browser tests, a Blazor navigation changes the URL before the new page renders. Wait for an element of the target page, not just the URL.
