using MachineTest.Api.Data;
using MachineTest.Api.Data.Interceptors;
using MachineTest.Api.Auth;
using MachineTest.Api.Common.Options;
using MachineTest.Api.Features.Orders;
using MachineTest.Api.Features.Products;
using MachineTest.Api.Features.Users;
using MachineTest.Api.Middleware;
using MachineTest.Api.Reliability;
using MachineTest.Api.Realtime;
using MachineTest.Api.Logging;
using Asp.Versioning;
using FluentValidation;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

namespace MachineTest.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddShopcartOptions(this IServiceCollection services, IConfiguration configuration)
    {
        // TRADE-OFF: bind options centrally so invalid infrastructure settings fail at boot instead of on first use.
        // This prevents a test or deployment from appearing healthy while holding unusable configuration.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection("Jwt"))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton(TimeProvider.System);
        return services;
    }

    public static IServiceCollection AddShopcartPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string provider = configuration["Database:Provider"] ?? "SqlServer";
        string mode = configuration["Database:Mode"] ?? "Docker";
        string connectionName = mode.Equals("LocalSqlServer", StringComparison.OrdinalIgnoreCase)
            ? "LocalSqlServer"
            : "Docker";
        string connectionString = configuration.GetConnectionString(connectionName)
            ?? configuration.GetConnectionString("Default")
            ?? "Server=localhost,1433;Database=shopcart;User Id=sa;Password=Your_password123!;TrustServerCertificate=True";

        // TRADE-OFF: select the provider once during composition; feature code depends only on EF abstractions.
        // This prevents provider-specific branching from spreading through services and controllers.
        services.AddSingleton<AuditingSaveChangesInterceptor>();
        services.AddSingleton<SlowQueryInterceptor>();
        services.AddScoped<IExecutionStrategyRunner, ExecutionStrategyRunner>();
        services.AddDbContextFactory<AppDbContext>((serviceProvider, options) =>
        {
            ConfigureDatabase(options, provider, connectionString);
            options.AddInterceptors(
                serviceProvider.GetRequiredService<AuditingSaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<SlowQueryInterceptor>());
        });
        return services;
    }

    public static IServiceCollection AddShopcartApi(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<UserTraceEnricher>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<OrderService>();
        services.AddScoped<ProductService>();
        services.AddScoped<UserService>();
        services.AddScoped<IValidator<PlaceOrderRequest>, PlaceOrderRequestValidator>();
        services.AddScoped<IValidator<UpdateOrderRequest>, UpdateOrderRequestValidator>();
        services.AddScoped<IValidator<RejectOrderRequest>, RejectOrderRequestValidator>();
        services.AddScoped<IValidator<ProductRequest>, ProductRequestValidator>();
        services.AddScoped<IValidator<CreateUserRequest>, CreateUserRequestValidator>();
        services.AddScoped<IValidator<UpdateUserRequest>, UpdateUserRequestValidator>();
        services.AddControllers(options => options.Filters.Add<ValidationFilter>());
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = true;
        }).AddMvc();
        services.AddOpenApi();
        services.AddCors(options => options.AddPolicy("Frontend", policy => policy
            .WithOrigins("http://localhost:5173", "https://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
        services.AddSignalR();
        services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();
        services.AddScoped<IOrderNotificationService, OrderNotificationService>();
        services.AddHealthChecks();
        return services;
    }

    public static IServiceCollection AddShopcartAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<Role>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                JwtOptions jwt = configuration.GetSection("Jwt").Get<JwtOptions>() ?? throw new InvalidOperationException("Jwt configuration is missing.");
                options.RequireHttpsMetadata = false;
                options.SaveToken = false;

                // Keep claim names as issued. With the default mapping "sub" becomes ClaimTypes.NameIdentifier, and every
                // FindFirst("sub") (auditing, idempotency scope, rate-limit partition, SignalR user id) silently got null.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(jwt.ClockSkewSeconds),
                    NameClaimType = "sub",
                    RoleClaimType = System.Security.Claims.ClaimTypes.Role
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        string? accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });
        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddShopcartReliability(this IServiceCollection services)
    {
        services.AddRateLimiter(RateLimitPolicies.Configure);
        services.AddHttpClient<ExternalCatalogClient>(client => client.BaseAddress = new Uri("https://example.invalid/")).AddStandardResilienceHandler();
        services.AddScoped<IdempotencyFilter>();
        return services;
    }

    private static void ConfigureDatabase(DbContextOptionsBuilder options, string provider, string connectionString)
    {
        if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        {
            options.UseNpgsql(connectionString, sql => sql.EnableRetryOnFailure());
            return;
        }

        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
    }
}

public static class WebApplicationExtensions
{
    public static WebApplication UseShopcartPipeline(this WebApplication app)
    {
        app.UseSerilogRequestLogging();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseMiddleware<StatusCodeProblemDetailsMiddleware>();
        app.UseCors("Frontend");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }

    public static WebApplication MapShopcartEndpoints(this WebApplication app)
    {
        app.MapOpenApi();
        app.MapScalarApiReference();
        app.MapHealthChecks("/health/live");
        app.MapControllers();
        app.MapHub<OrdersHub>("/hubs/orders");
        return app;
    }
}
