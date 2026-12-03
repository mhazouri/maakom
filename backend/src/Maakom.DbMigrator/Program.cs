using Maakom;
using Maakom.Data;
using Maakom.DbMigrator;
using Maakom.EntityFrameworkCore;
using Maakom.Integrations.Mock;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serilog;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;

Log.Logger = new LoggerConfiguration().MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Migrations", Serilog.Events.LogEventLevel.Information)
    .WriteTo.Console().CreateLogger();

var command = args.FirstOrDefault()?.ToLowerInvariant() ?? "migrate";
var host = Host.CreateDefaultBuilder(args)
    .UseAutofac()
    .UseSerilog()
    .ConfigureAppConfiguration(c => c.AddJsonFile("appsettings.json", optional: true).AddEnvironmentVariables())
    .ConfigureServices((ctx, services) => services.AddApplication<MaakomDbMigratorModule>())
    .Build();

await host.Services.GetRequiredService<IAbpApplicationWithExternalServiceProvider>().InitializeAsync(host.Services);
try
{
    var options = host.Services.GetRequiredService<IOptions<MaakomOptions>>().Value;
    using var scope = host.Services.CreateScope();
    var sp = scope.ServiceProvider;
    switch (command)
    {
        case "migrate":
            await MigrateAsync(sp);
            await sp.GetRequiredService<IDataSeeder>().SeedAsync();
            Log.Information("Database migrated and seeded (demo mode: {Demo})", options.DemoMode);
            break;
        case "reset-demo":
            if (!options.DemoMode)
            {
                Log.Error("Demo reset refused: Maakom__DemoMode is not enabled. The reset is disabled outside the demonstration environment.");
                return 2;
            }
            await MigrateAsync(sp);
            var summary = await sp.GetRequiredService<DemoDataResetService>().ResetAsync();
            Log.Information("Demo data reset: {Summary}", summary);
            break;
        default:
            Log.Error("Unknown command {Command}. Use 'migrate' or 'reset-demo'.", command);
            return 1;
    }
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Database migration failed");
    return 1;
}
finally
{
    await host.Services.GetRequiredService<IAbpApplicationWithExternalServiceProvider>().ShutdownAsync();
    await Log.CloseAndFlushAsync();
}

static async Task MigrateAsync(IServiceProvider sp)
{
    var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
    using var uow = uowManager.Begin(requiresNew: true, isTransactional: false);
    var db = await sp.GetRequiredService<Volo.Abp.EntityFrameworkCore.IDbContextProvider<MaakomDbContext>>().GetDbContextAsync();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    Log.Information("Applying {Count} pending migration(s)", pending.Count);
    await db.Database.MigrateAsync();
    await uow.CompleteAsync();
}

namespace Maakom.DbMigrator
{
    [DependsOn(typeof(AbpAutofacModule), typeof(MaakomApplicationModule), typeof(MaakomEntityFrameworkCoreModule))]
    public class MaakomDbMigratorModule : AbpModule
    {
        public override void ConfigureServices(ServiceConfigurationContext context)
        {
            context.Services.AddMaakomMockIntegrations(context.Services.GetConfiguration());
            Configure<Volo.Abp.BackgroundJobs.AbpBackgroundJobOptions>(o => o.IsJobExecutionEnabled = false);
            Configure<Volo.Abp.BackgroundWorkers.AbpBackgroundWorkerOptions>(o => o.IsEnabled = false);
        }
    }
}
