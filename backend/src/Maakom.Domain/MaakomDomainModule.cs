using Volo.Abp.AuditLogging;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.BlobStoring;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict;
using Volo.Abp.PermissionManagement;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.PermissionManagement.OpenIddict;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;

namespace Maakom;

[DependsOn(
    typeof(MaakomDomainSharedModule),
    typeof(AbpIdentityDomainModule),
    typeof(AbpOpenIddictDomainModule),
    typeof(AbpPermissionManagementDomainIdentityModule),
    typeof(AbpPermissionManagementDomainOpenIddictModule),
    typeof(AbpSettingManagementDomainModule),
    typeof(AbpAuditLoggingDomainModule),
    typeof(AbpBackgroundJobsDomainModule),
    typeof(AbpBlobStoringModule),
    typeof(AbpBackgroundWorkersModule),
    typeof(AbpDistributedLockingAbstractionsModule)
)]
public class MaakomDomainModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        // All timestamps are stored and processed in UTC (PostgreSQL timestamptz); clients render local/operational time.
        Configure<AbpClockOptions>(o => o.Kind = DateTimeKind.Utc);

        // Permissions and settings are defined in code (static); no dynamic definition stores are needed.
        Configure<PermissionManagementOptions>(o =>
        {
            o.IsDynamicPermissionStoreEnabled = false;
            o.SaveStaticPermissionsToDatabase = false;
        });
        Configure<SettingManagementOptions>(o =>
        {
            o.IsDynamicSettingStoreEnabled = false;
            o.SaveStaticSettingsToDatabase = false;
        });
    }
}

/// <summary>Blob container for case documents, voice notes and generated GOP documents.</summary>
[BlobContainerName("maakom-documents")]
public class MaakomDocumentsContainer
{
}
