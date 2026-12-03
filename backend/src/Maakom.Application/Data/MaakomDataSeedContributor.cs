using Maakom.Common;
using Maakom.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.SettingManagement;
using Volo.Abp.Uow;

namespace Maakom.Data;

/// <summary>Runs all seeders in order. Demonstration scenario data is only seeded when demo mode (or Seed:DemoData) is enabled.</summary>
public class MaakomDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly ReferenceDataSeeder _reference;
    private readonly IdentitySeeder _identity;
    private readonly OpenIddictSeeder _openIddict;
    private readonly DemoDataSeeder _demo;
    private readonly IConfiguration _configuration;
    private readonly MaakomOptions _options;
    private readonly ILogger<MaakomDataSeedContributor> _logger;

    public MaakomDataSeedContributor(ReferenceDataSeeder reference, IdentitySeeder identity, OpenIddictSeeder openIddict, DemoDataSeeder demo,
        IConfiguration configuration, IOptions<MaakomOptions> options, ILogger<MaakomDataSeedContributor> logger)
    {
        _reference = reference;
        _identity = identity;
        _openIddict = openIddict;
        _demo = demo;
        _configuration = configuration;
        _options = options.Value;
        _logger = logger;
    }

    [UnitOfWork(isTransactional: true)]
    public virtual async Task SeedAsync(DataSeedContext context)
    {
        await _reference.SeedAsync();
        await _identity.SeedRolesAndPermissionsAsync();
        await _openIddict.SeedAsync();
        var seedDemo = _options.DemoMode || _configuration.GetValue<bool>("Seed:DemoData");
        if (seedDemo)
        {
            await _identity.SeedStaffAsync();
            var summary = await _demo.SeedAsync();
            _logger.LogInformation("Demonstration data: {Summary}", summary);
        }
    }
}

/// <summary>Demo-only reset: removes operational data and re-seeds the deterministic demonstration scenarios.</summary>
public class DemoDataResetService : ITransientDependency
{
    private readonly IDemoDataStore _store;
    private readonly DemoDataSeeder _demo;
    private readonly IUnitOfWorkManager _uow;
    private readonly ISettingManager _settings;
    private readonly MaakomOptions _options;

    public DemoDataResetService(IDemoDataStore store, DemoDataSeeder demo, IUnitOfWorkManager uow, ISettingManager settings, IOptions<MaakomOptions> options)
    {
        _store = store;
        _demo = demo;
        _uow = uow;
        _settings = settings;
        _options = options.Value;
    }

    public async Task<string> ResetAsync()
    {
        if (!_options.DemoMode) throw new BusinessException(MaakomErrorCodes.DemoModeOnly);
        using (var uow = _uow.Begin(requiresNew: true, isTransactional: true))
        {
            await _store.TruncateOperationalDataAsync();
            await _settings.SetGlobalAsync(MaakomSettingNames.SlaAccelerationFactor, "1");
            await uow.CompleteAsync();
        }
        using (var uow = _uow.Begin(requiresNew: true, isTransactional: true))
        {
            var summary = await _demo.SeedAsync();
            await uow.CompleteAsync();
            return summary;
        }
    }
}
