# Gotchas

- Every POST needs `@Html.AntiForgeryToken()`. Antiforgery validation is a global filter, so a form without the token fails with 400.
- Routes are attribute-only (`MapControllers` with no conventional route). An action without a route attribute is not reachable.
- `action` and `controller` are reserved route parameter names. `{action:regex(...)}` makes the app fail at startup; use another name (`{verb}`).
- In Razor, an attribute value that contains a C# string with double quotes needs single quotes: `model='new PagerModel(..., "order")'`.
- After a POST that changes data, redirect (post/redirect/get). Re-render the view only to show validation or API errors, otherwise a browser refresh re-submits the form.
- Clear `ModelState` before changing posted values in the action (as the order editor and "use latest stock" do). Tag helpers prefer `ModelState` values over the model.
- Disabled inputs are not posted. The self-edit user dialog sends hidden fields for the locked role and active flag.
- `SessionEndedException` (refresh failed) is turned into a sign-out and redirect by `SessionEndedFilter`. Don't catch it in controllers.
- The API rotates the refresh token on every use. `SessionStore` serialises refreshes per session; a parallel refresh revokes the token family.
- Sessions and carts are in memory. Restarting the app signs everyone out and empties carts; more than one instance needs a shared store.
- The cart's idempotency key changes on every cart edit. A retried checkout of the same cart is replayed by the API rather than ordered twice; don't reuse a key across different carts.
- Live updates are server-sent events from `/live`, bridged from the API's SignalR hub. `site.js` swaps `<main data-live>` content, but it skips the swap while a dialog is open or an input has focus, so unsaved input is never overwritten.
- Dates are formatted on the server in the browser's time zone, which comes from the `tz` cookie set by the layout script. The first request before that cookie exists uses UTC.
- `site.css` is this app's own stylesheet. It shares no files with the React or Blazor CSS, so style changes need to be made in each UI.
