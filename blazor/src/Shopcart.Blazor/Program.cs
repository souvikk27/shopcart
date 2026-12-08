using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Shopcart.Blazor.Api;
using Shopcart.Blazor.Auth;
using Shopcart.Blazor.Components;
using Shopcart.Blazor.State;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();

// The browser holds only this app's session cookie. The API's access and refresh tokens stay on the server
// (SessionStore), so neither ever reaches the browser.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "shopcart_session";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/";
        options.Events.OnValidatePrincipal = async context =>
        {
            // Signed out elsewhere, refresh rejected, or this app restarted: the cookie no longer has tokens behind it.
            SessionStore sessions = context.HttpContext.RequestServices.GetRequiredService<SessionStore>();
            if (!sessions.Exists(SessionStore.SessionId(context.Principal)))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpClient(ApiClient.HttpClientName, client =>
        client.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5000"))
    // Cookies are attached by hand per session. A shared cookie jar would mix up users' refresh tokens.
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false });

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SessionStore>();
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<LiveUpdates>();
builder.Services.AddScoped<CartState>();
builder.Services.AddScoped<ClientTime>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
