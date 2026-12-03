using Maakom.Cases;
using Maakom.Common;
using Maakom.Insurance;
using Maakom.Integrations;
using Maakom.Permissions;
using Maakom.Reference;
using Maakom.Security;
using Maakom.Travel;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Citizens;

/// <summary>Citizen self-service: profile, family, emergency contacts, consents, devices, insurance card, trips and own cases.</summary>
[Authorize(MaakomPermissions.Citizen.SelfService)]
public class CitizenAppService : MaakomAppService
{
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<Dependent, Guid> _dependents;
    private readonly IRepository<EmergencyContact, Guid> _contacts;
    private readonly IRepository<CitizenDevice, Guid> _devices;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<TravelRecord, Guid> _trips;
    private readonly IRepository<Country, string> _countries;
    private readonly ICrashDetectionProvider _crash;
    private readonly CaseViewBuilder _views;

    public CitizenAppService(
        IRepository<Citizen, Guid> citizens,
        IRepository<Dependent, Guid> dependents,
        IRepository<EmergencyContact, Guid> contacts,
        IRepository<CitizenDevice, Guid> devices,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<InsurancePolicy, Guid> policies,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<TravelRecord, Guid> trips,
        IRepository<Country, string> countries,
        ICrashDetectionProvider crash,
        CaseViewBuilder views)
    {
        _citizens = citizens;
        _dependents = dependents;
        _contacts = contacts;
        _devices = devices;
        _coverages = coverages;
        _policies = policies;
        _insurers = insurers;
        _trips = trips;
        _countries = countries;
        _crash = crash;
        _views = views;
    }

    private async Task<(Citizen Citizen, ActorScope Actor)> MeAsync()
    {
        var actor = await GetActorAsync();
        if (!actor.IsCitizen) throw new BusinessException(MaakomErrorCodes.CitizenProfileMissing);
        return (await _citizens.GetAsync(actor.CitizenId!.Value), actor);
    }

    public async Task<CitizenProfileDto> GetProfileAsync()
    {
        var (c, actor) = await MeAsync();
        var countries = (await _countries.GetListAsync()).ToDictionary(x => x.Id);
        var trip = (await _trips.GetListAsync(t => t.CitizenId == c.Id && t.Status == TravelRecordStatus.Abroad)).OrderByDescending(t => t.DepartedAt).FirstOrDefault();
        var dependents = await _dependents.GetListAsync(d => d.CitizenId == c.Id);
        var followed = new List<FollowedCitizenDto>();
        foreach (var grant in await _dependents.GetListAsync(d => d.LinkedCitizenId == c.Id && d.CanFollowCases))
        {
            var owner = await _citizens.FindAsync(grant.CitizenId);
            if (owner is not null) followed.Add(new FollowedCitizenDto { CitizenId = owner.Id, FullNameEn = owner.FullNameEn, FullNameAr = owner.FullNameAr, Relationship = grant.Relationship.ToString() });
        }
        return new CitizenProfileDto
        {
            Id = c.Id,
            NationalIdMasked = Masking.MaskNationalId(c.NationalId),
            FullNameEn = c.FullNameEn,
            FullNameAr = c.FullNameAr,
            DateOfBirth = c.DateOfBirth,
            Gender = c.Gender,
            PhoneNumber = c.PhoneNumber,
            Email = c.Email,
            PassportNumber = c.PassportNumber,
            BloodType = c.BloodType,
            MedicalNotes = c.MedicalNotes,
            PreferredLanguage = c.PreferredLanguage,
            LocationSharing = c.LocationSharing,
            LocationSharingUpdatedAt = c.LocationSharingUpdatedAt,
            CrashDetectionConsent = c.CrashDetectionConsent,
            IdentityVerified = c.IdentityVerified,
            IdentityVerificationProvider = c.IdentityVerificationProvider,
            IsSynthetic = c.IsSynthetic,
            CurrentTrip = trip is null ? null : MapTrip(trip, countries),
            Dependents = dependents.Select(MapDependent).ToList(),
            EmergencyContacts = (await _contacts.GetListAsync(x => x.CitizenId == c.Id)).OrderByDescending(x => x.IsPrimary)
                .Select(x => new EmergencyContactDto { Id = x.Id, Name = x.Name, Relationship = x.Relationship, PhoneNumber = x.PhoneNumber, IsPrimary = x.IsPrimary }).ToList(),
            FollowedCitizens = followed
        };
    }

    public async Task<CitizenProfileDto> UpdateProfileAsync(UpdateProfileInput input)
    {
        var (c, actor) = await MeAsync();
        c.PhoneNumber = input.PhoneNumber;
        c.Email = input.Email;
        c.PreferredLanguage = input.PreferredLanguage;
        c.BloodType = input.BloodType;
        c.MedicalNotes = input.MedicalNotes;
        await _citizens.UpdateAsync(c, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.ProfileUpdated", nameof(Citizen), c.Id);
        return await GetProfileAsync();
    }

    public async Task<DependentDto> CreateDependentAsync(CreateUpdateDependentInput input)
    {
        var (c, actor) = await MeAsync();
        var d = new Dependent(GuidGenerator.Create(), c.Id, input.FullNameEn, input.FullNameAr, input.Relationship);
        await ApplyDependentAsync(d, input);
        await _dependents.InsertAsync(d, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.DependentAdded", nameof(Dependent), d.Id, details: $"follow={d.CanFollowCases}");
        return MapDependent(d);
    }

    public async Task<DependentDto> UpdateDependentAsync(Guid id, CreateUpdateDependentInput input)
    {
        var (c, actor) = await MeAsync();
        var d = await _dependents.FirstOrDefaultAsync(x => x.Id == id && x.CitizenId == c.Id) ?? throw new EntityNotFoundException(typeof(Dependent), id);
        d.FullNameEn = input.FullNameEn;
        d.FullNameAr = input.FullNameAr;
        d.Relationship = input.Relationship;
        await ApplyDependentAsync(d, input);
        await _dependents.UpdateAsync(d, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.DependentUpdated", nameof(Dependent), d.Id, details: $"follow={d.CanFollowCases}");
        return MapDependent(d);
    }

    private async Task ApplyDependentAsync(Dependent d, CreateUpdateDependentInput input)
    {
        d.DateOfBirth = input.DateOfBirth;
        d.NationalId = input.NationalId;
        d.CanFollowCases = input.CanFollowCases;
        d.LinkedCitizenId = string.IsNullOrWhiteSpace(input.NationalId) ? null : (await _citizens.FirstOrDefaultAsync(x => x.NationalId == input.NationalId))?.Id;
    }

    public async Task DeleteDependentAsync(Guid id)
    {
        var (c, actor) = await MeAsync();
        var d = await _dependents.FirstOrDefaultAsync(x => x.Id == id && x.CitizenId == c.Id) ?? throw new EntityNotFoundException(typeof(Dependent), id);
        await _dependents.DeleteAsync(d);
        await Audit.LogAsync(actor, "Citizen.DependentRemoved", nameof(Dependent), d.Id);
    }

    public async Task<EmergencyContactDto> CreateEmergencyContactAsync(CreateUpdateEmergencyContactInput input)
    {
        var (c, actor) = await MeAsync();
        if (input.IsPrimary) await ClearPrimaryAsync(c.Id);
        var e = new EmergencyContact(GuidGenerator.Create(), c.Id, input.Name, input.Relationship, input.PhoneNumber, input.IsPrimary);
        await _contacts.InsertAsync(e, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.EmergencyContactAdded", nameof(EmergencyContact), e.Id);
        return new EmergencyContactDto { Id = e.Id, Name = e.Name, Relationship = e.Relationship, PhoneNumber = e.PhoneNumber, IsPrimary = e.IsPrimary };
    }

    public async Task<EmergencyContactDto> UpdateEmergencyContactAsync(Guid id, CreateUpdateEmergencyContactInput input)
    {
        var (c, actor) = await MeAsync();
        var e = await _contacts.FirstOrDefaultAsync(x => x.Id == id && x.CitizenId == c.Id) ?? throw new EntityNotFoundException(typeof(EmergencyContact), id);
        if (input.IsPrimary) await ClearPrimaryAsync(c.Id);
        e.Name = input.Name;
        e.Relationship = input.Relationship;
        e.PhoneNumber = input.PhoneNumber;
        e.IsPrimary = input.IsPrimary;
        await _contacts.UpdateAsync(e, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.EmergencyContactUpdated", nameof(EmergencyContact), e.Id);
        return new EmergencyContactDto { Id = e.Id, Name = e.Name, Relationship = e.Relationship, PhoneNumber = e.PhoneNumber, IsPrimary = e.IsPrimary };
    }

    public async Task DeleteEmergencyContactAsync(Guid id)
    {
        var (c, actor) = await MeAsync();
        var e = await _contacts.FirstOrDefaultAsync(x => x.Id == id && x.CitizenId == c.Id) ?? throw new EntityNotFoundException(typeof(EmergencyContact), id);
        await _contacts.DeleteAsync(e);
        await Audit.LogAsync(actor, "Citizen.EmergencyContactRemoved", nameof(EmergencyContact), e.Id);
    }

    private async Task ClearPrimaryAsync(Guid citizenId)
    {
        foreach (var x in await _contacts.GetListAsync(x => x.CitizenId == citizenId && x.IsPrimary))
        {
            x.IsPrimary = false;
            await _contacts.UpdateAsync(x);
        }
    }

    /// <summary>Sets or revokes optional location sharing. Continuous location is never collected by default.</summary>
    public async Task<CitizenProfileDto> SetLocationPreferenceAsync(LocationPreferenceInput input)
    {
        var (c, actor) = await MeAsync();
        c.SetLocationSharing(input.Preference, Clock.Now);
        await _citizens.UpdateAsync(c, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.LocationConsentChanged", nameof(Citizen), c.Id, details: $"preference={input.Preference}");
        return await GetProfileAsync();
    }

    public async Task<CitizenProfileDto> SetCrashDetectionConsentAsync(CrashConsentInput input)
    {
        var (c, actor) = await MeAsync();
        c.SetCrashDetectionConsent(input.Consent, Clock.Now);
        await _citizens.UpdateAsync(c, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.CrashConsentChanged", nameof(Citizen), c.Id, details: $"consent={input.Consent}");
        return await GetProfileAsync();
    }

    /// <summary>Registers a device and returns its crash-detection capability (documented platform limitations).</summary>
    public async Task<DeviceCapabilityDto> RegisterDeviceAsync(RegisterDeviceInput input)
    {
        var (c, _) = await MeAsync();
        var capability = _crash.GetCapability(input.Platform.ToString());
        var device = await _devices.FirstOrDefaultAsync(d => d.CitizenId == c.Id && d.DeviceId == input.DeviceId);
        if (device is null)
        {
            device = new CitizenDevice(GuidGenerator.Create(), c.Id, input.DeviceId, input.Platform, Clock.Now);
            await _devices.InsertAsync(device);
        }
        device.Platform = input.Platform;
        device.PushToken = input.PushToken;
        device.AppVersion = input.AppVersion;
        device.CrashDetectionSupported = capability.Supported;
        device.CrashDetectionMechanism = capability.Mechanism;
        device.LastSeenAt = Clock.Now;
        await _devices.UpdateAsync(device, autoSave: true);
        return new DeviceCapabilityDto
        {
            Platform = capability.Platform, CrashDetectionSupported = capability.Supported, RequiresEntitlement = capability.RequiresEntitlement,
            Mechanism = capability.Mechanism, Limitations = capability.Limitations
        };
    }

    /// <summary>Digital insurance card (Active / Inactive / Pending verification).</summary>
    public async Task<InsuranceCardDto> GetInsuranceCardAsync()
    {
        var (c, _) = await MeAsync();
        var now = Clock.Now;
        var coverages = await _coverages.GetListAsync(x => x.CitizenId == c.Id);
        var current = coverages.Where(x => x.Status == CitizenCoverageStatus.Active || x.Status == CitizenCoverageStatus.PendingVerification)
                          .OrderByDescending(x => x.ActivatedAt).FirstOrDefault()
                      ?? coverages.Where(x => x.IsEffectiveAt(now)).OrderByDescending(x => x.ValidFrom).FirstOrDefault();
        var card = new InsuranceCardDto
        {
            CitizenNameEn = c.FullNameEn,
            CitizenNameAr = c.FullNameAr,
            NationalIdMasked = Masking.MaskNationalId(c.NationalId),
            Status = "Inactive"
        };
        if (current is null) return card;

        var policy = current.PolicyId == Guid.Empty ? null : await _policies.FindAsync(current.PolicyId, includeDetails: false);
        var insurer = current.InsuranceCompanyId.HasValue ? await _insurers.FindAsync(current.InsuranceCompanyId.Value) : null;
        var country = current.DestinationCountryCode is null ? null : await _countries.FindAsync(current.DestinationCountryCode);
        card.Status = current.Status switch
        {
            CitizenCoverageStatus.Active => "Active",
            CitizenCoverageStatus.PendingVerification => "PendingVerification",
            _ => current.IsEffectiveAt(now) ? "Active" : "Inactive"
        };
        card.CertificateNumber = current.CertificateNumber;
        card.PolicyCode = policy?.Code;
        card.PolicyNameEn = policy?.NameEn;
        card.PolicyNameAr = policy?.NameAr;
        card.InsurerNameEn = insurer?.NameEn;
        card.InsurerNameAr = insurer?.NameAr;
        card.InsurerPhone = insurer?.OperationsPhone;
        card.ValidFrom = current.ValidFrom;
        card.ValidTo = current.ValidTo;
        card.DestinationCountryCode = current.DestinationCountryCode;
        card.DestinationNameEn = country?.NameEn;
        card.DestinationNameAr = country?.NameAr;
        card.StatusReason = current.StatusReason;
        card.OverallLimit = policy?.OverallLimit;
        card.Currency = policy?.Currency;
        return card;
    }

    /// <summary>Benefits and exclusions of the demonstration policy (illustrative, not approved national insurance terms).</summary>
    [AllowAnonymous]
    public async Task<PolicyDto?> GetPolicyAsync()
    {
        var policy = (await _policies.GetListAsync(p => p.Status == InsurancePolicyStatus.Active, includeDetails: true)).OrderBy(p => p.Code).FirstOrDefault();
        return policy is null ? null : Admin.AdminMapping.MapPolicy(policy);
    }

    public async Task<List<TravelRecordDto>> GetTripsAsync()
    {
        var (c, _) = await MeAsync();
        var countries = (await _countries.GetListAsync()).ToDictionary(x => x.Id);
        return (await _trips.GetListAsync(t => t.CitizenId == c.Id)).OrderByDescending(t => t.DepartedAt).Select(t => MapTrip(t, countries)).ToList();
    }

    /// <summary>Optional self-registration of a trip (informational; coverage activation is driven by border events).</summary>
    public async Task<TravelRecordDto> RegisterTripAsync(RegisterTravelInput input)
    {
        var (c, actor) = await MeAsync();
        var country = await _countries.FindAsync(input.DestinationCountryCode.ToUpperInvariant());
        Require(country is not null, "Unknown destination country.");
        Require(input.PlannedReturnDate is null || input.PlannedReturnDate > input.DepartureDate, "Return date must be after departure.");
        var trip = new TravelRecord(GuidGenerator.Create(), c.Id, country!.Id, input.DepartureDate.ToUniversalTime(), TravelRecordSource.SelfRegistered)
        {
            DestinationCity = input.DestinationCity,
            PlannedReturnDate = input.PlannedReturnDate?.ToUniversalTime(),
            Notes = input.Notes
        };
        await _trips.InsertAsync(trip, autoSave: true);
        await Audit.LogAsync(actor, "Citizen.TripRegistered", nameof(TravelRecord), trip.Id, details: $"country={country.Id}");
        return MapTrip(trip, new Dictionary<string, Country> { [country.Id] = country });
    }

    /// <summary>The citizen's own cases plus cases of family members who authorised them to follow.</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<PagedResultDto<CaseSummaryDto>> GetMyCasesAsync(PagedResultRequestDto input)
    {
        var (c, actor) = await MeAsync();
        var q = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(x => x.ReportedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<CaseSummaryDto>(total, await _views.BuildSummariesAsync(list));
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<CaseSummaryDto?> GetActiveCaseAsync()
    {
        var (c, actor) = await MeAsync();
        var active = await CaseRepository.GetListAsync(x => x.CitizenId == c.Id &&
            (x.Status == EmergencyCaseStatus.New || x.Status == EmergencyCaseStatus.Acknowledged || x.Status == EmergencyCaseStatus.Assigned || x.Status == EmergencyCaseStatus.InProgress));
        var latest = active.OrderByDescending(x => x.ReportedAt).FirstOrDefault();
        return latest is null ? null : (await _views.BuildSummariesAsync([latest])).First();
    }

    private static DependentDto MapDependent(Dependent d) => new()
    {
        Id = d.Id, FullNameEn = d.FullNameEn, FullNameAr = d.FullNameAr, Relationship = d.Relationship, DateOfBirth = d.DateOfBirth,
        CanFollowCases = d.CanFollowCases, HasAccount = d.LinkedCitizenId.HasValue
    };

    private static TravelRecordDto MapTrip(TravelRecord t, IReadOnlyDictionary<string, Country> countries) => new()
    {
        Id = t.Id,
        DestinationCountryCode = t.DestinationCountryCode,
        DestinationNameEn = countries.TryGetValue(t.DestinationCountryCode, out var c1) ? c1.NameEn : null,
        DestinationNameAr = countries.TryGetValue(t.DestinationCountryCode, out var c2) ? c2.NameAr : null,
        DestinationCity = t.DestinationCity,
        DepartedAt = t.DepartedAt,
        ReturnedAt = t.ReturnedAt,
        PlannedReturnDate = t.PlannedReturnDate,
        Status = t.Status,
        Source = t.Source,
        TravelReference = t.TravelReference
    };
}
