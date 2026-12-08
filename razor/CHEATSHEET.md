# Cheatsheet

## Add an endpoint call

Add the records to `Api/ApiModels.cs`, then call `ApiClient` from a controller: `GetAsync<T>(path)` for reads, `SendAsync<T>(method, path, body, ifMatch, idempotencyKey)` for writes. Build query strings with `ApiClient.Query(...)`. Catch `ApiException` and put `exception.Message` into the view model or `TempData`.

## Add a page

Add an action with an attribute route (`[HttpGet("/thing")]`); there is no conventional route. Controllers that need sign-in derive from `AppController` (already `[Authorize]`); add `[Authorize(Roles = "Admin")]` for admin pages. Put the view in `Views/<Controller>/<Action>.cshtml` and the link in `Views/Shared/_Layout.cshtml`. Set `ViewData["Live"] = true` to have the page refresh on order events.

## Add a list page

Use `LoadListAsync<T>(path, defaultSort, defaultOrder, filters...)`, which reads page, pageSize, sort, order and search from the query string. Redirect when `PastLastPage(list)` returns a URL. In the view, use `<form method="get" data-filter>` for the toolbar, `SortLinks.Header(...)` for sortable columns and `<partial name="_Pager" model='new PagerModel(...)' />`.

## Build links that keep state

`Context.Request.With(("status", value))` returns the current URL with one value changed. It resets the page and drops the dialog flags unless you pass `("page", n)`. `null` or `""` removes a key.

## Add a dialog

Open it with a query flag (`?new=true`, `?edit={id}`) that the GET action turns into a form model. Render the overlay only when the model is set, and post the form back to the list URL. On a validation or API error, re-render the same view (`RenderAsync`); on success, `Redirect(Request.With())`. `site.js` closes it on Escape or a backdrop click via `data-close-url`.

## Add a form field

Add the property with DataAnnotations to the form class in `Models/ViewModels.cs` (mirror the API's rules), then `<input asp-for="Editor!.Field" />` and `<span class="field-error" asp-validation-for="Editor!.Field"></span>`. Dialog fields use a prefix, so bind with `[Bind(Prefix = "Editor")]`.

## Destructive actions

`<form method="post" data-confirm="Delete X?">` with `@Html.AntiForgeryToken()`. Send the ETag in a hidden field and pass it as `ifMatch`.

## Run and test

`dotnet run --project src/Shopcart.Mvc --launch-profile http` (http://localhost:5090, API on :5000), `dotnet test Shopcart.Mvc.slnx`.
