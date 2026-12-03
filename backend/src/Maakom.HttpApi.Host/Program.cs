using Maakom;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host
        .AddAppSettingsSecretsJson()
        .UseAutofac()
        .UseSerilog((context, services, logger) =>
        {
            logger
                .ReadFrom.Configuration(context.Configuration)
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("OpenIddict", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", "maakom-api")
                // Structured JSON logs; sensitive values are never logged by the application (see SECURITY.md).
                .Destructure.With<SensitiveDataDestructuringPolicy>();
            if (context.Configuration.GetValue("Logging:Json", true))
                logger.WriteTo.Async(c => c.Console(new RenderedCompactJsonFormatter()));
            else
                logger.WriteTo.Async(c => c.Console());
        });

    await builder.AddApplicationAsync<MaakomHttpApiHostModule>();
    var app = builder.Build();
    await app.InitializeApplicationAsync();
    Log.Information("MA'AKOM API started");
    await app.RunAsync();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "MA'AKOM API terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;
