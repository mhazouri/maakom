using Maakom.Common;
using Maakom.Evacuation;
using Maakom.Insurance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace Maakom.EntityFrameworkCore;

[DependsOn(
    typeof(MaakomDomainModule),
    typeof(AbpEntityFrameworkCorePostgreSqlModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpOpenIddictEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpAuditLoggingEntityFrameworkCoreModule),
    typeof(AbpBackgroundJobsEntityFrameworkCoreModule)
)]
public class MaakomEntityFrameworkCoreModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        // Npgsql: all DateTime values are UTC (timestamptz).
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", false);
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<MaakomDbContext>(options =>
        {
            options.AddDefaultRepositories(includeAllEntities: true);
            options.Entity<InsurancePolicy>(o => o.DefaultWithDetailsFunc = q => q.Include(p => p.Benefits).Include(p => p.Exclusions));
            options.Entity<MedicalEvacuation>(o => o.DefaultWithDetailsFunc = q => q.Include(e => e.Segments));
        });

        Configure<AbpDbContextOptions>(options =>
        {
            options.UseNpgsql(npgsql => npgsql.UseNetTopologySuite());
        });
    }
}

/// <summary>PostgreSQL sequences for human-readable references.</summary>
public class EfReferenceSequenceProvider : IReferenceSequenceProvider, ITransientDependency
{
    private static readonly HashSet<string> Allowed =
    [
        ReferenceSequences.Case, ReferenceSequences.Gop, ReferenceSequences.Exceptional, ReferenceSequences.Certificate
    ];

    private readonly IDbContextProvider<MaakomDbContext> _dbContextProvider;

    public EfReferenceSequenceProvider(IDbContextProvider<MaakomDbContext> dbContextProvider) => _dbContextProvider = dbContextProvider;

    public async Task<long> NextAsync(string sequenceName, CancellationToken ct = default)
    {
        // Whitelisted names only – never interpolate caller input into SQL.
        if (!Allowed.Contains(sequenceName)) throw new ArgumentOutOfRangeException(nameof(sequenceName));
        var db = await _dbContextProvider.GetDbContextAsync();
        return await db.Database.SqlQueryRaw<long>($"SELECT nextval('\"{sequenceName}\"') AS \"Value\"").SingleAsync(ct);
    }
}
