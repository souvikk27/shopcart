using MachineTest.Api.Extensions;
using MachineTest.Api.Data;
using MachineTest.Api.Logging;
using Serilog;
using System.Globalization;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.With(services.GetRequiredService<UserTraceEnricher>())
        .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
        .WriteTo.File("logs/shopcart-.log", formatProvider: CultureInfo.InvariantCulture, rollingInterval: RollingInterval.Day));

    builder.Services.AddShopcartOptions(builder.Configuration);
    builder.Services.AddShopcartPersistence(builder.Configuration);
    builder.Services.AddShopcartApi();
    builder.Services.AddShopcartAuth(builder.Configuration);
    builder.Services.AddShopcartReliability();

    WebApplication app = builder.Build();
    await app.InitializeAsync();
    app.UseShopcartPipeline();
    app.MapShopcartEndpoints();
    await app.RunAsync();
}
catch (Exception exception)
{
    Log.Fatal(exception, "Shopcart terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
