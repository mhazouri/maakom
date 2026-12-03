using Volo.Abp.Settings;
using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Evacuation;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Permissions;
using Maakom.Reference;
using Maakom.Settings;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Maakom.Admin;

/// <summary>System administration: users, organisations &amp; jurisdictions, permissions matrix, platform settings, SLA policies, insurance policies, templates and reference data.</summary>
[Authorize(MaakomPermissions.Admin.Default)]
public class AdminAppService : MaakomAppService
{
    private readonly IRepository<Organization, Guid> _organizations;
    private readonly IRepository<Jurisdiction, Guid> _jurisdictions;
    private readonly IRepository<OrganizationMember, Guid> _members;
    private readonly IIdentityUserRepository _users;
    private readonly IdentityUserManager _userManager;
    private readonly IPermissionGrantRepository _grants;
    private readonly IPermissionDefinitionManager _definitions;
    private readonly ISettingManager _settings;
    private readonly IRepository<SlaPolicy, Guid> _slaPolicies;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<NotificationTemplate, Guid> _templates;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<ExchangeRate, Guid> _rates;
    private readonly IRepository<TransportProvider, Guid> _providers;

    public AdminAppService(
        IRepository<Organization, Guid> organizations,
        IRepository<Jurisdiction, Guid> jurisdictions,
        IRepository<OrganizationMember, Guid> members,
        IIdentityUserRepository users,
        IdentityUserManager userManager,
        IPermissionGrantRepository grants,
        IPermissionDefinitionManager definitions,
        ISettingManager settings,
        IRepository<SlaPolicy, Guid> slaPolicies,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<InsurancePolicy, Guid> policies,
        IRepository<NotificationTemplate, Guid> templates,
        IRepository<Hospital, Guid> hospitals,
        IRepository<ExchangeRate, Guid> rates,
        IRepository<TransportProvider, Guid> providers)
    {
        _organizations = organizations;
        _jurisdictions = jurisdictions;
        _members = members;
        _users = users;
        _userManager = userManager;
        _grants = grants;
        _definitions = definitions;
        _settings = settings;
        _slaPolicies = slaPolicies;
        _insurers = insurers;
        _policies = policies;
        _templates = templates;
        _hospitals = hospitals;
        _rates = rates;
        _providers = providers;
    }

    // ---- Organisations ----------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Organizations)]
    public async Task<List<OrganizationDto>> GetOrganizationsAsync(OrganizationType? type = null)
    {
        var orgs = await _organizations.GetListAsync(o => type == null || o.Type == type);
        var jurisdictions = await _jurisdictions.GetListAsync();
        var members = await _members.GetListAsync();
        return orgs.OrderBy(o => o.Type).ThenBy(o => o.NameEn).Select(o => MapOrg(o, jurisdictions, members)).ToList();
    }

    [Authorize(MaakomPermissions.Admin.Organizations)]
    public async Task<OrganizationDto> CreateOrganizationAsync(CreateUpdateOrganizationInput input)
    {
        var actor = await GetActorAsync();
        Require(!await _organizations.AnyAsync(o => o.Code == input.Code), "Organisation code already exists.");
        var org = new Organization(GuidGenerator.Create(), input.Code.Trim().ToUpperInvariant(), input.NameEn, input.NameAr, input.Type);
        Apply(org, input);
        await _organizations.InsertAsync(org, autoSave: true);
        await SetJurisdictionAsync(org.Id, input.Jurisdiction);
        await Audit.LogAsync(actor, "Admin.OrganizationCreated", nameof(Organization), org.Id, details: $"code={org.Code}; type={org.Type}");
        return MapOrg(org, await _jurisdictions.GetListAsync(j => j.OrganizationId == org.Id), new());
    }

    [Authorize(MaakomPermissions.Admin.Organizations)]
    public async Task<OrganizationDto> UpdateOrganizationAsync(Guid id, CreateUpdateOrganizationInput input)
    {
        var actor = await GetActorAsync();
        var org = await _organizations.GetAsync(id);
        org.NameEn = input.NameEn;
        org.NameAr = input.NameAr;
        Apply(org, input);
        await _organizations.UpdateAsync(org, autoSave: true);
        await SetJurisdictionAsync(org.Id, input.Jurisdiction);
        await Audit.LogAsync(actor, "Admin.OrganizationUpdated", nameof(Organization), org.Id, details: $"active={org.IsActive}; jurisdiction={string.Join('|', input.Jurisdiction)}");
        return MapOrg(org, await _jurisdictions.GetListAsync(j => j.OrganizationId == org.Id), await _members.GetListAsync(m => m.OrganizationId == org.Id));
    }

    private static void Apply(Organization org, CreateUpdateOrganizationInput input)
    {
        org.CountryCode = input.CountryCode?.ToUpperInvariant();
        org.City = input.City;
        org.Phone = input.Phone;
        org.Email = input.Email;
        org.IsActive = input.IsActive;
    }

    private async Task SetJurisdictionAsync(Guid orgId, List<string> countries)
    {
        var existing = await _jurisdictions.GetListAsync(j => j.OrganizationId == orgId);
        var wanted = countries.Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length == 2).Distinct().ToHashSet();
        foreach (var j in existing.Where(j => !wanted.Contains(j.CountryCode))) await _jurisdictions.DeleteAsync(j);
        foreach (var c in wanted.Where(c => existing.All(j => j.CountryCode != c))) await _jurisdictions.InsertAsync(new Jurisdiction(GuidGenerator.Create(), orgId, c));
    }

    private static OrganizationDto MapOrg(Organization o, List<Jurisdiction> jurisdictions, List<OrganizationMember> members) => new()
    {
        Id = o.Id, Code = o.Code, NameEn = o.NameEn, NameAr = o.NameAr, Type = o.Type, CountryCode = o.CountryCode, City = o.City, Phone = o.Phone,
        Email = o.Email, IsFictional = o.IsFictional, IsActive = o.IsActive,
        Jurisdiction = jurisdictions.Where(j => j.OrganizationId == o.Id).Select(j => j.CountryCode).OrderBy(c => c).ToList(),
        MemberCount = members.Count(m => m.OrganizationId == o.Id)
    };

    // ---- Users ------------------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Users)]
    public async Task<PagedResultDto<UserDto>> GetUsersAsync(PagedAndSortedResultRequestDto input, string? filter = null)
    {
        var total = await _users.GetCountAsync(filter);
        var users = await _users.GetListAsync(sorting: "UserName", maxResultCount: input.MaxResultCount, skipCount: input.SkipCount, filter: filter);
        var members = await _members.GetListAsync();
        var orgs = (await _organizations.GetListAsync()).ToDictionary(o => o.Id);
        var result = new List<UserDto>();
        foreach (var u in users) result.Add(await MapUserAsync(u, members, orgs));
        return new PagedResultDto<UserDto>(total, result);
    }

    [Authorize(MaakomPermissions.Admin.Users)]
    public async Task<UserDto> CreateUserAsync(CreateUserInput input)
    {
        var actor = await GetActorAsync();
        ValidateRoles(input.Roles);
        var user = new IdentityUser(GuidGenerator.Create(), input.UserName, input.Email);
        user.Name = input.Name;
        user.SetPhoneNumber(input.PhoneNumber, false);
        (await _userManager.CreateAsync(user, input.Password)).CheckErrors();
        (await _userManager.SetRolesAsync(user, input.Roles)).CheckErrors();
        await SetMembershipAsync(user.Id, input.OrganizationId);
        await Audit.LogAsync(actor, "Admin.UserCreated", nameof(IdentityUser), user.Id, details: $"user={input.UserName}; roles={string.Join('|', input.Roles)}");
        return await MapUserAsync(user, await _members.GetListAsync(), (await _organizations.GetListAsync()).ToDictionary(o => o.Id));
    }

    [Authorize(MaakomPermissions.Admin.Users)]
    public async Task<UserDto> UpdateUserAsync(Guid id, UpdateUserInput input)
    {
        var actor = await GetActorAsync();
        ValidateRoles(input.Roles);
        var user = await _userManager.GetByIdAsync(id);
        if (user.Id == actor.UserId && !input.Roles.Contains(MaakomRoles.SystemAdministrator)) Require(false, "You cannot remove your own administrator role.");
        user.Name = input.Name;
        (await _userManager.SetEmailAsync(user, input.Email)).CheckErrors();
        (await _userManager.SetPhoneNumberAsync(user, input.PhoneNumber)).CheckErrors();
        user.SetIsActive(input.IsActive);
        (await _userManager.UpdateAsync(user)).CheckErrors();
        (await _userManager.SetRolesAsync(user, input.Roles)).CheckErrors();
        await SetMembershipAsync(user.Id, input.OrganizationId);
        await Audit.LogAsync(actor, "Admin.UserUpdated", nameof(IdentityUser), user.Id, details: $"active={input.IsActive}; roles={string.Join('|', input.Roles)}");
        return await MapUserAsync(user, await _members.GetListAsync(), (await _organizations.GetListAsync()).ToDictionary(o => o.Id));
    }

    private static void ValidateRoles(List<string> roles)
    {
        var unknown = roles.Where(r => !MaakomRoles.All.Contains(r)).ToList();
        if (unknown.Count > 0) throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", $"Unknown roles: {string.Join(", ", unknown)}");
    }

    private async Task SetMembershipAsync(Guid userId, Guid? organizationId)
    {
        var current = await _members.FirstOrDefaultAsync(m => m.UserId == userId);
        if (organizationId is null)
        {
            if (current is not null) await _members.DeleteAsync(current);
            return;
        }
        await _organizations.GetAsync(organizationId.Value);
        if (current is null) await _members.InsertAsync(new OrganizationMember(GuidGenerator.Create(), userId, organizationId.Value));
        else if (current.OrganizationId != organizationId)
        {
            current.OrganizationId = organizationId.Value;
            await _members.UpdateAsync(current);
        }
    }

    private async Task<UserDto> MapUserAsync(IdentityUser u, List<OrganizationMember> members, Dictionary<Guid, Organization> orgs)
    {
        var orgId = members.FirstOrDefault(m => m.UserId == u.Id)?.OrganizationId;
        return new UserDto
        {
            Id = u.Id, UserName = u.UserName, Name = $"{u.Name} {u.Surname}".Trim(), Email = u.Email, PhoneNumber = u.PhoneNumber, IsActive = u.IsActive,
            Roles = (await _users.GetRoleNamesAsync(u.Id)).OrderBy(r => r).ToList(),
            OrganizationId = orgId, OrganizationName = orgId.HasValue ? orgs.GetValueOrDefault(orgId.Value)?.NameEn : null,
            IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow
        };
    }

    /// <summary>Effective role permissions as stored in the database (least-privilege matrix).</summary>
    [Authorize(MaakomPermissions.Admin.Users)]
    public async Task<PermissionMatrixDto> GetPermissionMatrixAsync()
    {
        var all = (await _definitions.GetPermissionsAsync()).Where(p => p.Name.StartsWith("Maakom.")).Select(p => p.Name).OrderBy(n => n).ToList();
        var result = new PermissionMatrixDto { AllPermissions = all };
        foreach (var role in MaakomRoles.All)
        {
            var grants = await _grants.GetListAsync(RolePermissionValueProvider.ProviderName, role);
            var users = await _users.GetListByNormalizedRoleNameAsync(role.ToUpperInvariant());
            result.Roles.Add(new RolePermissionsDto { Role = role, Permissions = grants.Select(g => g.Name).Where(n => n.StartsWith("Maakom.")).OrderBy(n => n).ToList(), UserCount = users.Count });
        }
        return result;
    }

    // ---- Settings ---------------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Settings)]
    public async Task<PlatformSettingsDto> GetSettingsAsync() => new()
    {
        SlaAccelerationFactor = await SettingProvider.GetAsync(MaakomSettingNames.SlaAccelerationFactor, 1),
        InsurerAllocationStrategy = Enum.TryParse<InsurerAllocationStrategy>(await SettingProvider.GetOrNullAsync(MaakomSettingNames.InsurerAllocationStrategy), out var s) ? s : InsurerAllocationStrategy.WeightedPool,
        DefaultInsurerCode = await SettingProvider.GetOrNullAsync(MaakomSettingNames.DefaultInsurerCode) ?? "",
        CoverageReturnGraceHours = await SettingProvider.GetAsync(MaakomSettingNames.CoverageReturnGraceHours, 24),
        CoverageAutoActivation = await SettingProvider.GetAsync(MaakomSettingNames.CoverageAutoActivation, true),
        CrashConfirmationSeconds = await SettingProvider.GetAsync(MaakomSettingNames.CrashConfirmationSeconds, 60),
        CrashAutoCreateOnTimeout = await SettingProvider.GetAsync(MaakomSettingNames.CrashAutoCreateOnTimeout, true),
        AttachmentMaxSizeMb = await SettingProvider.GetAsync(MaakomSettingNames.AttachmentMaxSizeMb, 10),
        RetentionClosedCaseLocationDays = await SettingProvider.GetAsync(MaakomSettingNames.RetentionClosedCaseLocationDays, 90),
        RetentionCaseYears = await SettingProvider.GetAsync(MaakomSettingNames.RetentionCaseYears, 7),
        ExceptionalFundingModel = await SettingProvider.GetOrNullAsync(MaakomSettingNames.ExceptionalFundingModel) ?? "",
        ReportingCurrency = await SettingProvider.GetOrNullAsync(MaakomSettingNames.ReportingCurrency) ?? "SAR"
    };

    [Authorize(MaakomPermissions.Admin.Settings)]
    public async Task<PlatformSettingsDto> UpdateSettingsAsync(UpdatePlatformSettingsInput input)
    {
        var actor = await GetActorAsync();
        Require(input.SlaAccelerationFactor is >= 1 and <= 3600, "SLA acceleration must be between 1 and 3600.");
        if (input.SlaAccelerationFactor > 1) EnsureDemoMode();
        Require(input.AttachmentMaxSizeMb is >= 1 and <= 50, "Attachment limit must be between 1 and 50 MB.");
        Require(input.CrashConfirmationSeconds is >= 10 and <= 600, "Crash confirmation must be between 10 and 600 seconds.");
        Require(input.ReportingCurrency.Length == 3, "Reporting currency must be an ISO code.");
        await _settings.SetGlobalAsync(MaakomSettingNames.SlaAccelerationFactor, input.SlaAccelerationFactor.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.InsurerAllocationStrategy, input.InsurerAllocationStrategy.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.DefaultInsurerCode, input.DefaultInsurerCode);
        await _settings.SetGlobalAsync(MaakomSettingNames.CoverageReturnGraceHours, input.CoverageReturnGraceHours.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.CoverageAutoActivation, input.CoverageAutoActivation.ToString().ToLowerInvariant());
        await _settings.SetGlobalAsync(MaakomSettingNames.CrashConfirmationSeconds, input.CrashConfirmationSeconds.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.CrashAutoCreateOnTimeout, input.CrashAutoCreateOnTimeout.ToString().ToLowerInvariant());
        await _settings.SetGlobalAsync(MaakomSettingNames.AttachmentMaxSizeMb, input.AttachmentMaxSizeMb.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.RetentionClosedCaseLocationDays, input.RetentionClosedCaseLocationDays.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.RetentionCaseYears, input.RetentionCaseYears.ToString());
        await _settings.SetGlobalAsync(MaakomSettingNames.ExceptionalFundingModel, input.ExceptionalFundingModel);
        await _settings.SetGlobalAsync(MaakomSettingNames.ReportingCurrency, input.ReportingCurrency.ToUpperInvariant());
        await Audit.LogAsync(actor, "Admin.SettingsUpdated", "Settings", "global",
            details: $"slaFactor={input.SlaAccelerationFactor}; allocation={input.InsurerAllocationStrategy}; defaultInsurer={input.DefaultInsurerCode}");
        return await GetSettingsAsync();
    }

    // ---- SLA policies -----------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Settings)]
    public async Task<List<SlaPolicyDto>> GetSlaPoliciesAsync() =>
        (await _slaPolicies.GetListAsync()).OrderBy(p => p.Action).Select(p => new SlaPolicyDto
        {
            Id = p.Id, Code = p.Code, NameEn = p.NameEn, NameAr = p.NameAr, Action = p.Action, AppliesToPriority = p.AppliesToPriority,
            ExcludesPriority = p.ExcludesPriority, TargetSeconds = p.TargetSeconds, WarningPercent = p.WarningPercent, IsRecurring = p.IsRecurring,
            NotifySupervisor = p.NotifySupervisor, NotifyInsurer = p.NotifyInsurer, IsActive = p.IsActive
        }).ToList();

    [Authorize(MaakomPermissions.Admin.Settings)]
    public async Task<List<SlaPolicyDto>> UpdateSlaPolicyAsync(Guid id, UpdateSlaPolicyInput input)
    {
        var actor = await GetActorAsync();
        var p = await _slaPolicies.GetAsync(id);
        p.TargetSeconds = input.TargetSeconds;
        p.WarningPercent = input.WarningPercent;
        p.IsRecurring = input.IsRecurring;
        p.NotifyInsurer = input.NotifyInsurer;
        p.IsActive = input.IsActive;
        await _slaPolicies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.SlaPolicyUpdated", nameof(SlaPolicy), p.Id, details: $"code={p.Code}; target={p.TargetSeconds}s; active={p.IsActive}");
        return await GetSlaPoliciesAsync();
    }

    // ---- Insurers & policies ----------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<List<InsuranceCompanyDto>> GetInsurersAsync() => (await _insurers.GetListAsync()).OrderBy(i => i.Code).Select(AdminMapping.MapInsurer).ToList();

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<InsuranceCompanyDto> UpdateInsurerAsync(Guid id, UpdateInsuranceCompanyInput input)
    {
        var actor = await GetActorAsync();
        var i = await _insurers.GetAsync(id);
        i.IsActive = input.IsActive;
        i.PoolShare = input.PoolShare;
        i.OperationsPhone = input.OperationsPhone;
        i.OperationsEmail = input.OperationsEmail;
        await _insurers.UpdateAsync(i, autoSave: true);
        await Audit.LogAsync(actor, "Admin.InsurerUpdated", nameof(InsuranceCompany), i.Id, details: $"active={i.IsActive}; share={i.PoolShare}");
        return AdminMapping.MapInsurer(i);
    }

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<List<PolicyDto>> GetPoliciesAsync() =>
        (await _policies.GetListAsync(includeDetails: true)).OrderBy(p => p.Code).Select(AdminMapping.MapPolicy).ToList();

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<PolicyDto> UpdatePolicyAsync(Guid id, UpdatePolicyInput input)
    {
        var actor = await GetActorAsync();
        var p = await _policies.GetAsync(id, includeDetails: true);
        p.NameEn = input.NameEn;
        p.NameAr = input.NameAr;
        p.DescriptionEn = input.DescriptionEn;
        p.DescriptionAr = input.DescriptionAr;
        p.Status = input.Status;
        p.OverallLimit = input.OverallLimit;
        p.Currency = input.Currency.ToUpperInvariant();
        p.MaxTripDays = input.MaxTripDays;
        p.TerminationRule = input.TerminationRule;
        p.ReturnGraceHours = input.ReturnGraceHours;
        p.MinimumAgeYears = input.MinimumAgeYears;
        await _policies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.PolicyUpdated", nameof(InsurancePolicy), p.Id, details: $"code={p.Code}; status={p.Status}; limit={p.OverallLimit} {p.Currency}");
        return AdminMapping.MapPolicy(p);
    }

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<PolicyDto> AddBenefitAsync(Guid policyId, CreateUpdateBenefitInput input)
    {
        var actor = await GetActorAsync();
        var p = await _policies.GetAsync(policyId, includeDetails: true);
        p.Benefits.Add(new CoverageBenefit(GuidGenerator.Create(), p.Id, input.Code, input.NameEn, input.NameAr, input.LimitAmount, input.Currency)
        {
            DescriptionEn = input.DescriptionEn, DescriptionAr = input.DescriptionAr, SortOrder = p.Benefits.Count + 1
        });
        await _policies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.BenefitAdded", nameof(InsurancePolicy), p.Id, details: $"benefit={input.Code}");
        return AdminMapping.MapPolicy(p);
    }

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<PolicyDto> RemoveBenefitAsync(Guid policyId, Guid benefitId)
    {
        var actor = await GetActorAsync();
        var p = await _policies.GetAsync(policyId, includeDetails: true);
        p.Benefits.RemoveAll(b => b.Id == benefitId);
        await _policies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.BenefitRemoved", nameof(InsurancePolicy), p.Id, details: $"benefit={benefitId}");
        return AdminMapping.MapPolicy(p);
    }

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<PolicyDto> AddExclusionAsync(Guid policyId, CreateUpdateExclusionInput input)
    {
        var actor = await GetActorAsync();
        var p = await _policies.GetAsync(policyId, includeDetails: true);
        p.Exclusions.Add(new CoverageExclusion(GuidGenerator.Create(), p.Id, input.Code, input.NameEn, input.NameAr, input.ExcludedCategory)
        {
            DescriptionEn = input.DescriptionEn, DescriptionAr = input.DescriptionAr
        });
        await _policies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.ExclusionAdded", nameof(InsurancePolicy), p.Id, details: $"exclusion={input.Code}");
        return AdminMapping.MapPolicy(p);
    }

    [Authorize(MaakomPermissions.Admin.Policies)]
    public async Task<PolicyDto> RemoveExclusionAsync(Guid policyId, Guid exclusionId)
    {
        var actor = await GetActorAsync();
        var p = await _policies.GetAsync(policyId, includeDetails: true);
        p.Exclusions.RemoveAll(b => b.Id == exclusionId);
        await _policies.UpdateAsync(p, autoSave: true);
        await Audit.LogAsync(actor, "Admin.ExclusionRemoved", nameof(InsurancePolicy), p.Id, details: $"exclusion={exclusionId}");
        return AdminMapping.MapPolicy(p);
    }

    // ---- Templates --------------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.Templates)]
    public async Task<List<NotificationTemplateDto>> GetTemplatesAsync() =>
        (await _templates.GetListAsync()).OrderBy(t => t.Code).Select(MapTemplate).ToList();

    [Authorize(MaakomPermissions.Admin.Templates)]
    public async Task<NotificationTemplateDto> UpdateTemplateAsync(Guid id, UpdateNotificationTemplateInput input)
    {
        var actor = await GetActorAsync();
        var t = await _templates.GetAsync(id);
        var channels = input.ExternalChannels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Require(channels.All(c => Enum.TryParse<NotificationChannel>(c, true, out _)), "Unknown notification channel.");
        t.TitleEn = input.TitleEn;
        t.TitleAr = input.TitleAr;
        t.BodyEn = input.BodyEn;
        t.BodyAr = input.BodyAr;
        t.ExternalChannels = string.Join(",", channels);
        t.IsActive = input.IsActive;
        await _templates.UpdateAsync(t, autoSave: true);
        await Audit.LogAsync(actor, "Admin.TemplateUpdated", nameof(NotificationTemplate), t.Id, details: $"code={t.Code}");
        return MapTemplate(t);
    }

    private static NotificationTemplateDto MapTemplate(NotificationTemplate t) => new()
    {
        Id = t.Id, Code = t.Code, TitleEn = t.TitleEn, TitleAr = t.TitleAr, BodyEn = t.BodyEn, BodyAr = t.BodyAr,
        ExternalChannels = t.ExternalChannels, Severity = t.Severity, IsActive = t.IsActive
    };

    // ---- Reference data ---------------------------------------------------------------------

    [Authorize(MaakomPermissions.Admin.ReferenceData)]
    public async Task<HospitalDto> CreateHospitalAsync(CreateUpdateHospitalInput input)
    {
        var actor = await GetActorAsync();
        Require(!await _hospitals.AnyAsync(h => h.Code == input.Code), "Hospital code already exists.");
        var h = new Hospital(GuidGenerator.Create(), input.Code, input.NameEn, input.NameAr, input.CountryCode.ToUpperInvariant(), input.City, input.Latitude, input.Longitude);
        ApplyHospital(h, input);
        await _hospitals.InsertAsync(h, autoSave: true);
        await Audit.LogAsync(actor, "Admin.HospitalCreated", nameof(Hospital), h.Id, details: $"code={h.Code}");
        return CaseViewBuilder.MapHospital(h);
    }

    [Authorize(MaakomPermissions.Admin.ReferenceData)]
    public async Task<HospitalDto> UpdateHospitalAsync(Guid id, CreateUpdateHospitalInput input)
    {
        var actor = await GetActorAsync();
        var h = await _hospitals.GetAsync(id);
        h.NameEn = input.NameEn;
        h.NameAr = input.NameAr;
        h.CountryCode = input.CountryCode.ToUpperInvariant();
        h.City = input.City;
        h.SetCoordinates(input.Latitude, input.Longitude);
        ApplyHospital(h, input);
        await _hospitals.UpdateAsync(h, autoSave: true);
        await Audit.LogAsync(actor, "Admin.HospitalUpdated", nameof(Hospital), h.Id, details: $"code={h.Code}");
        return CaseViewBuilder.MapHospital(h);
    }

    private static void ApplyHospital(Hospital h, CreateUpdateHospitalInput input)
    {
        h.Address = input.Address;
        h.Phone = input.Phone;
        h.IsPartner = input.IsPartner;
        h.AcceptsGop = input.AcceptsGop;
        h.HasEmergencyDepartment = input.HasEmergencyDepartment;
        h.IsReceivingFacilityInKingdom = input.IsReceivingFacilityInKingdom;
        h.Specialties = input.Specialties;
    }

    [Authorize(MaakomPermissions.Admin.ReferenceData)]
    public async Task<List<ExchangeRateDto>> GetExchangeRatesAsync() =>
        (await _rates.GetListAsync()).OrderBy(r => r.FromCurrency).ThenByDescending(r => r.EffectiveDate).Select(r => new ExchangeRateDto
        {
            Id = r.Id, FromCurrency = r.FromCurrency, ToCurrency = r.ToCurrency, Rate = r.Rate, EffectiveDate = r.EffectiveDate, Source = r.Source
        }).ToList();

    [Authorize(MaakomPermissions.Admin.ReferenceData)]
    public async Task<List<ExchangeRateDto>> CreateExchangeRateAsync(CreateExchangeRateInput input)
    {
        var actor = await GetActorAsync();
        var from = input.FromCurrency.ToUpperInvariant();
        var to = input.ToCurrency.ToUpperInvariant();
        Require(from != to, "Currencies must differ.");
        var existing = await _rates.FirstOrDefaultAsync(r => r.FromCurrency == from && r.ToCurrency == to && r.EffectiveDate == input.EffectiveDate);
        if (existing is not null)
        {
            existing.Rate = input.Rate;
            existing.Source = input.Source;
            await _rates.UpdateAsync(existing);
        }
        else
        {
            await _rates.InsertAsync(new ExchangeRate(GuidGenerator.Create(), from, to, input.Rate, input.EffectiveDate, input.Source));
        }
        await Audit.LogAsync(actor, "Admin.ExchangeRateSet", nameof(ExchangeRate), $"{from}->{to}", details: $"rate={input.Rate}; date={input.EffectiveDate}; source={input.Source}");
        await CurrentUnitOfWork!.SaveChangesAsync();
        return await GetExchangeRatesAsync();
    }

    [Authorize(MaakomPermissions.Admin.ReferenceData)]
    public async Task<List<TransportProviderDto>> GetTransportProvidersAsync() =>
        (await _providers.GetListAsync()).OrderBy(p => p.NameEn).Select(p => new TransportProviderDto
        {
            Id = p.Id, Code = p.Code, NameEn = p.NameEn, NameAr = p.NameAr, Type = p.Type, CountriesServed = p.CountriesServed, Phone = p.Phone,
            IsActive = p.IsActive, IsFictional = p.IsFictional
        }).ToList();
}
