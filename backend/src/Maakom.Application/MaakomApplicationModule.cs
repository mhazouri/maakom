using Maakom.Branding;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Application;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;

namespace Maakom;

[DependsOn(
    typeof(MaakomDomainModule),
    typeof(MaakomApplicationContractsModule),
    typeof(AbpDddApplicationModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpPermissionManagementApplicationModule)
)]
public class MaakomApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        Configure<MaakomOptions>(configuration.GetSection("Maakom"));
    }
}

/// <summary>Deployment options (appsettings section "Maakom"). Business settings live in the setting store.</summary>
public class MaakomOptions
{
    /// <summary>Demonstration mode: enables the landing page, simulator, demo reset and SLA acceleration.</summary>
    public bool DemoMode { get; set; }
    /// <summary>Public base URL used for issuer, links and redirect URIs (e.g. http://localhost:8080).</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:8080";
    /// <summary>Runs the background workers (outbox, SLA, deliveries) in this process.</summary>
    public bool RunBackgroundWorkers { get; set; } = true;
    public int WorkerIntervalSeconds { get; set; } = 2;
    public int ReopenWindowDays { get; set; } = 30;
    public string WebhookSecret { get; set; } = "";
    public int WebhookToleranceSeconds { get; set; } = 300;
    public string? DemoPassword { get; set; }
    /// <summary>
    /// Shows the shared demonstration password on the landing and sign-in pages (demo mode only). Turn off for a deployment
    /// reachable from the internet and give the password to the evaluators separately.
    /// </summary>
    public bool ShowDemoPassword { get; set; } = true;
    public string Version { get; set; } = "1.0.0";

    /// <summary>The demonstration credential as the public pages may show it: null unless demo mode is on and showing is allowed.</summary>
    public string? VisibleDemoCredential(string? value) => DemoMode && ShowDemoPassword ? value : null;
    /// <summary>Visual brand of every client: <c>maakum</c> (default) or <c>classic</c> (see <see cref="MaakomBrands"/>).</summary>
    public string Brand { get; set; } = MaakomBrands.Default;

    public BrandProfile GetBrand() => MaakomBrands.Resolve(Brand);
}
