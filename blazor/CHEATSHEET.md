# Cheatsheet

## Add an endpoint call

Add the request/response records to `Api/ApiModels.cs` (JSON is camelCase, matching the API). Call it through `ApiClient`: `GetAsync<T>(path)` for reads, `SendAsync<T>(method, path, body, ifMatch, idempotencyKey)` for writes. Build query strings with `ApiClient.Query(...)`, which drops null and empty values. Catch `ApiException` in the page and show `exception.Message`.

## Add a page

Create `Components/Pages/<Name>.razor` with `@page`, and add `@attribute [Authorize]` or `[Authorize(Roles = "Admin")]`. If the page should reload when orders change, inherit `LivePage` (`@inherits LivePage`) and implement `ReloadAsync()`. Add the link to the sidebar in `Components/Layout/MainLayout.razor`.

## Keep list state in the URL

Declare `[SupplyParameterFromQuery] public int? Page { get; set; }` (and so on for search, sort and filters), load the data in `OnParametersSetAsync`, and change the state with the `QueryNavigation` helpers (`Navigation.SetQuery(key, value)`, `SetSort(...)`, `ClearQuery()`). Back and forward, reload, and shared links then all work without extra code.

## Add a form field

Add the property and its DataAnnotations rules to the form model (mirror the API's FluentValidation rules), bind it with `InputText`/`InputNumber`/`InputSelect`, and show errors with `<FieldError For="() => Model.Field" />`. Server-side validation failures arrive as `ApiException`; its `Message` already joins the API's field errors into one sentence, so show it in an `error-banner`.

## Handle a conflict (409)

Send the ETag you loaded with `ifMatch`. On `exception.IsConflict` (or `ErrorCode == "concurrency_conflict"`), show the latest server values (`exception.ServerValues<T>()`) and let the user decide; never retry automatically.

## Add an icon

Add the lucide path data to `Components/Shared/Icon.razor` and use `<Icon Name="name" Size="16" />`.

## Change styles

Edit `ui/src/styles.css`, run `pnpm build` in `ui/`, and copy `ui/dist/assets/index-*.css` over `wwwroot/app.css`. Restart the app (or rebuild) so static asset fingerprints update.

## Run and test

`dotnet run --project src/Shopcart.Blazor` (http://localhost:5080, API on :5000), `dotnet test Shopcart.Blazor.slnx`.
