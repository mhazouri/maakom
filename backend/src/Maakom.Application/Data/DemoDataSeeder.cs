using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Common;
using Maakom.Communication;
using Maakom.Evacuation;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Reference;
using Maakom.Sla;
using Maakom.Travel;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.Data;

public sealed record DemoCitizenAccount(string UserName, string NationalId, string NameEn, string NameAr, string Purpose);

/// <summary>
/// Synthetic, deterministic demonstration data: 55 citizens, family members, trips and coverages, and ~60 emergency cases across
/// every lifecycle stage in France, United Kingdom, Türkiye, United States, Germany, UAE, Egypt and Thailand.
/// No real personal data is used; all names, identifiers and phone numbers are fictional.
/// </summary>
public class DemoDataSeeder : ITransientDependency
{
    public static readonly DemoCitizenAccount[] CitizenAccounts =
    [
        new("citizen.demo", "1000000001", "Abdullah Al-Harbi", "عبدالله الحربي", "At home – coverage INACTIVE (scenario 1: trigger departure, then SOS)"),
        new("citizen.france", "1000000002", "Sara Al-Qahtani", "سارة القحطاني", "In France – coverage ACTIVE (scenario 2: SOS in France)"),
        new("citizen.family", "1000000003", "Noura Al-Harbi", "نورة الحربي", "Family member authorised to follow Abdullah's cases"),
        new("citizen.uk", "1000000004", "Faisal Al-Dosari", "فيصل الدوسري", "In the UK with an active case (isolation tests: citizen B)"),
        new("citizen.turkiye", "1000000005", "Khalid Al-Mutlaq", "خالد المطلق", "In Türkiye WITHOUT coverage (scenario 5: exceptional coverage)"),
        new("citizen.thailand", "1000000006", "Huda Al-Shamrani", "هدى الشمراني", "In Thailand, crash detection consent ON (scenario 8)")
    ];

    private static readonly string[] MaleEn = ["Mohammed", "Ahmed", "Saud", "Fahad", "Nasser", "Bandar", "Rakan", "Ziyad", "Hamad", "Yousef", "Saleh", "Ibrahim", "Majed", "Tariq", "Waleed"];
    private static readonly string[] MaleAr = ["محمد", "أحمد", "سعود", "فهد", "ناصر", "بندر", "راكان", "زياد", "حمد", "يوسف", "صالح", "إبراهيم", "ماجد", "طارق", "وليد"];
    private static readonly string[] FemaleEn = ["Lama", "Reem", "Jawaher", "Shahad", "Ghada", "Areej", "Hind", "Maha", "Wafa", "Latifa", "Rawan", "Dalal", "Afnan", "Nouf", "Asma"];
    private static readonly string[] FemaleAr = ["لمى", "ريم", "جواهر", "شهد", "غادة", "أريج", "هند", "مها", "وفاء", "لطيفة", "روان", "دلال", "أفنان", "نوف", "أسماء"];
    private static readonly string[] FamilyEn = ["Al-Otaibi", "Al-Zahrani", "Al-Ghamdi", "Al-Shehri", "Al-Malki", "Al-Enezi", "Al-Subaie", "Al-Rashidi", "Al-Balawi", "Al-Juhani", "Al-Asmari", "Al-Yami", "Al-Hazmi", "Al-Khaldi", "Al-Saeed"];
    private static readonly string[] FamilyAr = ["العتيبي", "الزهراني", "الغامدي", "الشهري", "المالكي", "العنزي", "السبيعي", "الرشيدي", "البلوي", "الجهني", "الأسمري", "اليامي", "الحازمي", "الخالدي", "السعيد"];

    private static readonly (string Country, string City, double Lat, double Lng, string Hospital, string Currency)[] Places =
    [
        ("FR", "Paris", 48.857, 2.352, "FR-PAR-01", "EUR"), ("FR", "Nice", 43.703, 7.266, "FR-NCE-01", "EUR"),
        ("GB", "London", 51.507, -0.128, "GB-LON-01", "GBP"), ("GB", "Manchester", 53.481, -2.243, "GB-MAN-01", "GBP"),
        ("TR", "Istanbul", 41.008, 28.978, "TR-IST-01", "TRY"), ("TR", "Antalya", 36.897, 30.713, "TR-ANT-01", "TRY"),
        ("US", "New York", 40.713, -74.006, "US-NYC-01", "USD"), ("US", "Houston", 29.760, -95.370, "US-HOU-01", "USD"),
        ("DE", "Munich", 48.135, 11.582, "DE-MUC-01", "EUR"), ("DE", "Berlin", 52.520, 13.405, "DE-BER-01", "EUR"),
        ("AE", "Dubai", 25.204, 55.271, "AE-DXB-01", "AED"), ("AE", "Abu Dhabi", 24.453, 54.377, "AE-AUH-01", "AED"),
        ("EG", "Cairo", 30.044, 31.236, "EG-CAI-01", "EGP"), ("EG", "Sharm El Sheikh", 27.916, 34.330, "EG-SSH-01", "EGP"),
        ("TH", "Bangkok", 13.756, 100.502, "TH-BKK-01", "THB"), ("TH", "Phuket", 7.880, 98.392, "TH-HKT-01", "THB")
    ];

    private enum Stage
    {
        New, Acknowledged, Assigned, CoverageVerified, Referred, InsurerAcknowledged, InsurerAccepted, HospitalAccepted, GopRequested,
        GopIssued, UnderTreatment, Discharged, Resolved, Closed
    }

    private enum EvacStage { None, Requested, MedicalReview, Approved, Scheduled, InTransit, Completed }

    private sealed class CaseSpec
    {
        public Citizen? Citizen;
        public int PlaceIndex;
        public EmergencyCategory Category;
        public CasePriority Priority;
        public DateTime ReportedAt;
        public Stage Stage;
        public EvacStage Evac;
        public bool Cancelled;
        public bool Ineligible;
        public ExceptionalRequestStatus? Exceptional;
        public bool LateAcknowledgement;
        public bool InsurerAckBreach;
        public string Description = "";
        public CaseSource Source = CaseSource.MobileSos;
    }

    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<Dependent, Guid> _dependents;
    private readonly IRepository<EmergencyContact, Guid> _contacts;
    private readonly IRepository<TravelRecord, Guid> _trips;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<TransportProvider, Guid> _providers;
    private readonly IRepository<Organization, Guid> _orgs;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRepository<CaseTimelineEvent, Guid> _timeline;
    private readonly IRepository<StateTransition, Guid> _transitions;
    private readonly IRepository<CaseAssignment, Guid> _assignments;
    private readonly IRepository<CaseLocation, Guid> _locations;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<MedicalClearance, Guid> _clearances;
    private readonly IRepository<SlaPolicy, Guid> _slaPolicies;
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<ExceptionalCoverageRequest, Guid> _exceptional;
    private readonly IRepository<Conversation, Guid> _conversations;
    private readonly IRepository<Message, Guid> _messages;
    private readonly IRepository<Notification, Guid> _notifications;
    private readonly IRepository<CaseNote, Guid> _notes;
    private readonly IRepository<Country, string> _countries;
    private readonly IdentitySeeder _identity;
    private readonly IdentityUserManager _userManager;
    private readonly ReferenceGenerator _references;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly IUnitOfWorkManager _uowManager;

    private Random _rng = new(2026);
    private DateTime _now;
    private Dictionary<string, (Guid Id, string Name)> _staff = new();
    private Dictionary<string, Hospital> _hospitalByCode = new();
    private List<InsuranceCompany> _insurerList = new();
    private Dictionary<string, SlaPolicy> _policyByCode = new();

    public DemoDataSeeder(
        IRepository<Citizen, Guid> citizens, IRepository<Dependent, Guid> dependents, IRepository<EmergencyContact, Guid> contacts,
        IRepository<TravelRecord, Guid> trips, IRepository<CitizenCoverage, Guid> coverages, IRepository<InsurancePolicy, Guid> policies,
        IRepository<InsuranceCompany, Guid> insurers, IRepository<Hospital, Guid> hospitals, IRepository<TransportProvider, Guid> providers,
        IRepository<Organization, Guid> orgs, IRepository<EmergencyCase, Guid> cases, IRepository<CaseTimelineEvent, Guid> timeline,
        IRepository<StateTransition, Guid> transitions, IRepository<CaseAssignment, Guid> assignments, IRepository<CaseLocation, Guid> locations,
        IRepository<HospitalAdmission, Guid> admissions, IRepository<GuaranteeOfPayment, Guid> gops, IRepository<MedicalEvacuation, Guid> evacuations,
        IRepository<MedicalClearance, Guid> clearances, IRepository<SlaPolicy, Guid> slaPolicies, IRepository<SlaInstance, Guid> sla,
        IRepository<Escalation, Guid> escalations, IRepository<ExceptionalCoverageRequest, Guid> exceptional, IRepository<Conversation, Guid> conversations,
        IRepository<Message, Guid> messages, IRepository<Notification, Guid> notifications, IRepository<CaseNote, Guid> notes,
        IRepository<Country, string> countries, IdentitySeeder identity, IdentityUserManager userManager, ReferenceGenerator references,
        IGuidGenerator guid, IClock clock, IUnitOfWorkManager uowManager)
    {
        _uowManager = uowManager;
        _citizens = citizens; _dependents = dependents; _contacts = contacts; _trips = trips; _coverages = coverages; _policies = policies;
        _insurers = insurers; _hospitals = hospitals; _providers = providers; _orgs = orgs; _cases = cases; _timeline = timeline;
        _transitions = transitions; _assignments = assignments; _locations = locations; _admissions = admissions; _gops = gops;
        _evacuations = evacuations; _clearances = clearances; _slaPolicies = slaPolicies; _sla = sla; _escalations = escalations;
        _exceptional = exceptional; _conversations = conversations; _messages = messages; _notifications = notifications; _notes = notes;
        _countries = countries; _identity = identity; _userManager = userManager; _references = references; _guid = guid; _clock = clock;
    }

    public async Task<string> SeedAsync()
    {
        if (await _cases.AnyAsync()) return "Demo data already present.";
        _rng = new Random(2026);
        _now = _clock.Now;
        await LoadLookupsAsync();
        var citizens = await SeedCitizensAsync();
        await _uowManager.Current!.SaveChangesAsync();
        var caseCount = await SeedCasesAsync(citizens);
        return $"Seeded {citizens.Count} citizens and {caseCount} emergency cases.";
    }

    private async Task LoadLookupsAsync()
    {
        foreach (var a in IdentitySeeder.StaffAccounts)
        {
            var u = await _userManager.FindByNameAsync(a.UserName);
            if (u is not null) _staff[a.UserName] = (u.Id, a.Name);
        }
        _hospitalByCode = (await _hospitals.GetListAsync()).ToDictionary(h => h.Code);
        _insurerList = (await _insurers.GetListAsync()).OrderBy(i => i.Code).ToList();
        _policyByCode = (await _slaPolicies.GetListAsync()).ToDictionary(p => p.Code);
    }

    // ---------------------------------------------------------------- citizens -----------------

    private async Task<List<Citizen>> SeedCitizensAsync()
    {
        var policy = (await _policies.GetListAsync()).First();
        var gsi = _insurerList.First(i => i.Code == ReferenceDataSeeder.Codes.Gsi);
        var nca = _insurerList.First(i => i.Code == ReferenceDataSeeder.Codes.Nca);
        var rst = _insurerList.First(i => i.Code == ReferenceDataSeeder.Codes.Rst);
        var result = new List<Citizen>();

        for (var i = 1; i <= 55; i++)
        {
            var nationalId = $"10000000{i:D2}";
            var account = CitizenAccounts.FirstOrDefault(a => a.NationalId == nationalId);
            var female = account is null ? i % 3 == 0 : account.UserName is "citizen.france" or "citizen.family" or "citizen.thailand";
            string nameEn, nameAr;
            if (account is not null) { nameEn = account.NameEn; nameAr = account.NameAr; }
            else
            {
                var first = (i * 7) % 15;
                var fam = (i * 11) % 15;
                nameEn = $"{(female ? FemaleEn[first] : MaleEn[first])} {FamilyEn[fam]}";
                nameAr = $"{(female ? FemaleAr[first] : MaleAr[first])} {FamilyAr[fam]}";
            }

            var citizen = await _citizens.FirstOrDefaultAsync(c => c.NationalId == nationalId);
            if (citizen is null)
            {
                citizen = new Citizen(_guid.Create(), nationalId, nameEn, nameAr, new DateOnly(1960 + (i * 13) % 45, 1 + i % 12, 1 + i % 27), female ? Gender.Female : Gender.Male)
                {
                    PhoneNumber = $"+9665000{i:D5}",
                    Email = $"citizen{i:D2}@demo.maakom.invalid",
                    PassportNumber = $"X{9000000 + i * 37}",
                    BloodType = new[] { "O+", "A+", "B+", "AB+", "O-", "A-" }[i % 6],
                    PreferredLanguage = i % 5 == 0 ? "en" : "ar",
                    IsSynthetic = true
                };
                citizen.MarkIdentityVerified("Nafath (simulated)", _now.AddDays(-200 + i));
                if (account?.UserName == "citizen.thailand") citizen.SetCrashDetectionConsent(true, _now.AddDays(-5));
                if (account?.UserName == "citizen.uk") citizen.SetLocationSharing(LocationSharingPreference.DuringActiveCase, _now.AddDays(-10));
                await _citizens.InsertAsync(citizen, autoSave: true);
            }

            if (account is not null && citizen.UserId is null)
            {
                var user = await _identity.EnsureUserAsync(account.UserName, nameEn, $"{account.UserName}@demo.maakom.invalid", citizen.PhoneNumber, MaakomRoles.Citizen);
                citizen.UserId = user.Id;
                await _citizens.UpdateAsync(citizen, autoSave: true);
            }

            await _contacts.InsertAsync(new EmergencyContact(_guid.Create(), citizen.Id, female ? $"{MaleEn[i % 15]} {FamilyEn[(i * 11) % 15]}" : $"{FemaleEn[i % 15]} {FamilyEn[(i * 11) % 15]}",
                female ? "Husband" : "Wife", $"+9665100{i:D5}", true));
            if (i % 2 == 0) await _contacts.InsertAsync(new EmergencyContact(_guid.Create(), citizen.Id, $"{MaleEn[(i + 3) % 15]} {FamilyEn[(i * 11) % 15]}", "Brother", $"+9665200{i:D5}", false));
            if (i % 4 == 0) await _dependents.InsertAsync(new Dependent(_guid.Create(), citizen.Id, $"{(i % 8 == 0 ? FemaleEn : MaleEn)[(i + 5) % 15]} {FamilyEn[(i * 11) % 15]}",
                $"{(i % 8 == 0 ? FemaleAr : MaleAr)[(i + 5) % 15]} {FamilyAr[(i * 11) % 15]}", i % 8 == 0 ? FamilyRelationship.Daughter : FamilyRelationship.Son)
            { DateOfBirth = new DateOnly(2012 + i % 10, 3, 14) });
            result.Add(citizen);

            // Travel & coverage: personas are explicit; others: ~65% abroad with coverage.
            switch (account?.UserName)
            {
                case "citizen.demo":
                case "citizen.family":
                    break; // at home, no coverage
                case "citizen.france":
                    await TripWithCoverageAsync(citizen, "FR", _now.AddDays(-3), policy, gsi, null);
                    break;
                case "citizen.uk":
                    await TripWithCoverageAsync(citizen, "GB", _now.AddDays(-8), policy, nca, null);
                    break;
                case "citizen.thailand":
                    await TripWithCoverageAsync(citizen, "TH", _now.AddDays(-5), policy, rst, null);
                    break;
                case "citizen.turkiye":
                    await _trips.InsertAsync(new TravelRecord(_guid.Create(), citizen.Id, "TR", _now.AddDays(-4), TravelRecordSource.SelfRegistered)
                    { DestinationCity = "Istanbul", Notes = "Self-registered; no border departure recorded" });
                    break;
                default:
                    if (i % 3 != 0)
                    {
                        var place = Places[i % Places.Length];
                        // A completed earlier trip for some, to show multiple trips.
                        if (i % 5 == 0) await TripWithCoverageAsync(citizen, Places[(i + 3) % Places.Length].Country, _now.AddDays(-120), policy, _insurerList[(i + 1) % 3], _now.AddDays(-100));
                        await TripWithCoverageAsync(citizen, place.Country, _now.AddDays(-(i % 20) - 2), policy, _insurerList[i % 3], null);
                    }
                    break;
            }
        }

        // Family-follow grant: Noura (citizen.family) may follow Abdullah's cases.
        var abdullah = result.First(c => c.NationalId == "1000000001");
        var noura = result.First(c => c.NationalId == "1000000003");
        await _dependents.InsertAsync(new Dependent(_guid.Create(), abdullah.Id, noura.FullNameEn, noura.FullNameAr, FamilyRelationship.Spouse)
        {
            NationalId = noura.NationalId, LinkedCitizenId = noura.Id, CanFollowCases = true, DateOfBirth = noura.DateOfBirth
        });
        return result;
    }

    private async Task TripWithCoverageAsync(Citizen citizen, string country, DateTime departed, InsurancePolicy policy, InsuranceCompany insurer, DateTime? returned)
    {
        var trip = new TravelRecord(_guid.Create(), citizen.Id, country, departed, TravelRecordSource.BorderEvent) { TravelReference = $"SV{_rng.Next(100, 999)}" };
        var cov = new CitizenCoverage(_guid.Create(), citizen.Id, policy.Id, await _references.NextCertificateAsync());
        cov.Activate(insurer.Id, trip.Id, country, departed, null, departed.AddMinutes(1));
        if (returned.HasValue)
        {
            trip.MarkReturned(returned.Value, null);
            cov.Terminate(returned.Value.AddHours(24), "Citizen returned to Saudi Arabia.", returned.Value);
        }
        await _trips.InsertAsync(trip);
        await _coverages.InsertAsync(cov);
    }

    // ---------------------------------------------------------------- cases --------------------

    private async Task<int> SeedCasesAsync(List<Citizen> citizens)
    {
        var specs = new List<CaseSpec>();
        var covered = (await _coverages.GetListAsync(c => c.Status == CitizenCoverageStatus.Active)).Select(c => c.CitizenId).ToHashSet();
        var pool = citizens.Where(c => covered.Contains(c.Id) && CitizenAccounts.All(a => a.NationalId != c.NationalId)).ToList();
        var categories = new[] { EmergencyCategory.Accident, EmergencyCategory.Cardiac, EmergencyCategory.Respiratory, EmergencyCategory.Trauma,
            EmergencyCategory.AcuteIllness, EmergencyCategory.Neurological, EmergencyCategory.Infectious, EmergencyCategory.Burns, EmergencyCategory.Poisoning };
        var descriptions = new Dictionary<EmergencyCategory, string>
        {
            [EmergencyCategory.Accident] = "Road traffic accident, leg injury, conscious and breathing.",
            [EmergencyCategory.Cardiac] = "Severe chest pain and shortness of breath.",
            [EmergencyCategory.Respiratory] = "Acute asthma attack not responding to inhaler.",
            [EmergencyCategory.Trauma] = "Fall from stairs with suspected wrist fracture.",
            [EmergencyCategory.AcuteIllness] = "High fever and dehydration for two days.",
            [EmergencyCategory.Neurological] = "Sudden weakness on one side and slurred speech.",
            [EmergencyCategory.Infectious] = "Suspected food poisoning with vomiting.",
            [EmergencyCategory.Burns] = "Second-degree burns on the arm from a kitchen accident.",
            [EmergencyCategory.Poisoning] = "Possible allergic reaction to medication."
        };

        CaseSpec Spec(int idx, Stage stage, int daysAgo, EvacStage evac = EvacStage.None)
        {
            var cat = categories[idx % categories.Length];
            return new CaseSpec
            {
                Citizen = pool[idx % pool.Count],
                PlaceIndex = idx % Places.Length,
                Category = cat,
                Priority = InferPriority(cat, idx),
                ReportedAt = _now.AddDays(-daysAgo).AddMinutes(-_rng.Next(30, 600)),
                Stage = stage,
                Evac = evac,
                Description = descriptions[cat]
            };
        }

        var i = 0;
        // Open queue: new / acknowledged / assigned
        for (var k = 0; k < 4; k++) { var s = Spec(i++, Stage.New, 0); s.ReportedAt = _now.AddMinutes(-(25 + k * 17)); s.LateAcknowledgement = true; specs.Add(s); }
        for (var k = 0; k < 3; k++) { var s = Spec(i++, Stage.Acknowledged, 0); s.ReportedAt = _now.AddMinutes(-(70 + k * 20)); specs.Add(s); }
        for (var k = 0; k < 4; k++) { var s = Spec(i++, Stage.Assigned, 0); s.ReportedAt = _now.AddHours(-(2 + k)); specs.Add(s); }
        // In progress at various stages
        foreach (var stage in new[] { Stage.CoverageVerified, Stage.Referred, Stage.Referred, Stage.InsurerAcknowledged, Stage.InsurerAccepted, Stage.HospitalAccepted,
                     Stage.GopRequested, Stage.GopRequested, Stage.GopIssued, Stage.UnderTreatment, Stage.UnderTreatment, Stage.Discharged })
        {
            var s = Spec(i++, stage, _rng.Next(0, 3));
            if (stage == Stage.Referred && i % 2 == 0) s.InsurerAckBreach = true;
            specs.Add(s);
        }
        // Active evacuations
        foreach (var ev in new[] { EvacStage.Requested, EvacStage.MedicalReview, EvacStage.Approved, EvacStage.Scheduled, EvacStage.InTransit })
        {
            var s = Spec(i++, Stage.UnderTreatment, _rng.Next(2, 6), ev);
            s.Priority = CasePriority.Critical;
            specs.Add(s);
        }
        // Exceptional coverage cases (ineligible coverage)
        foreach (var ex in new ExceptionalRequestStatus?[] { ExceptionalRequestStatus.Submitted, ExceptionalRequestStatus.Approved, ExceptionalRequestStatus.Rejected })
        {
            var s = Spec(i++, Stage.CoverageVerified, _rng.Next(1, 8));
            s.Ineligible = true;
            s.Exceptional = ex;
            s.Citizen = citizens.Where(c => !covered.Contains(c.Id) && CitizenAccounts.All(a => a.NationalId != c.NationalId)).ElementAt(i % 10);
            specs.Add(s);
        }
        // Resolved & closed history (incl. completed evacuations)
        for (var k = 0; k < 6; k++) specs.Add(Spec(i++, Stage.Resolved, _rng.Next(1, 6)));
        for (var k = 0; k < 20; k++) specs.Add(Spec(i++, Stage.Closed, _rng.Next(6, 60), k % 7 == 0 ? EvacStage.Completed : EvacStage.None));
        for (var k = 0; k < 3; k++) { var s = Spec(i++, Stage.New, _rng.Next(1, 20)); s.Cancelled = true; s.Description = "Request sent by mistake."; specs.Add(s); }

        // Persona cases
        var sara = citizens.First(c => c.NationalId == "1000000002");
        var faisal = citizens.First(c => c.NationalId == "1000000004");
        specs.Add(new CaseSpec { Citizen = sara, PlaceIndex = 0, Category = EmergencyCategory.AcuteIllness, Priority = CasePriority.Medium, ReportedAt = _now.AddDays(-45),
            Stage = Stage.Closed, Description = "Severe migraine and vomiting during a previous trip." });
        specs.Add(new CaseSpec { Citizen = faisal, PlaceIndex = 2, Category = EmergencyCategory.Trauma, Priority = CasePriority.High, ReportedAt = _now.AddHours(-26),
            Stage = Stage.HospitalAccepted, Description = "Cycling accident in Hyde Park, suspected collarbone fracture." });

        foreach (var spec in specs) await BuildCaseAsync(spec);
        await SeedUnidentifiedEmbassyCaseAsync();
        await SeedPersonaExtrasAsync(faisal, sara);
        return specs.Count + 1;
    }

    private static CasePriority InferPriority(EmergencyCategory c, int idx) => c switch
    {
        EmergencyCategory.Cardiac or EmergencyCategory.Neurological or EmergencyCategory.Respiratory => CasePriority.Critical,
        EmergencyCategory.Accident or EmergencyCategory.Trauma or EmergencyCategory.Burns => CasePriority.High,
        _ => idx % 4 == 0 ? CasePriority.Low : CasePriority.Medium
    };

    private async Task BuildCaseAsync(CaseSpec s)
    {
        var place = Places[s.PlaceIndex];
        var hospital = _hospitalByCode[place.Hospital];
        var citizen = s.Citizen!;
        var t = s.ReportedAt;
        var officer = _staff[(s.PlaceIndex % 2 == 0) ? "ops.officer" : "ops.officer2"];
        var ops = (officer.Id, officer.Name);
        var supervisor = _staff["ops.supervisor"];

        var c = new EmergencyCase(_guid.Create(), await _references.NextCaseReferenceAsync(), s.Source, place.Country, citizen.FullNameEn, s.Category, s.Priority, t);
        c.SetReporter(citizen.UserId, null, $"seed-{Guid.NewGuid():N}", t.AddSeconds(-1));
        c.SetPatient(citizen.Id, null, citizen.FullNameEn, false, false);
        c.Description = s.Description;
        c.SetLocation(place.Lat + _rng.NextDouble() * 0.04 - 0.02, place.Lng + _rng.NextDouble() * 0.04 - 0.02, 12 + _rng.Next(0, 40), $"{place.City} city centre", place.City);
        c.AlternativePhone = citizen.PhoneNumber;
        var coverage = (await _coverages.GetListAsync(x => x.CitizenId == citizen.Id)).Where(x => x.IsEffectiveAt(t)).OrderByDescending(x => x.ValidFrom).FirstOrDefault();
        c.LinkCoverage(coverage?.Id);
        var insurer = coverage?.InsuranceCompanyId is { } insId ? _insurerList.First(x => x.Id == insId) : _insurerList[s.PlaceIndex % 3];

        var transitions = new List<StateTransition>();
        var timeline = new List<CaseTimelineEvent>();
        void Tr(StateChange ch, DateTime at, string actor, string? reason = null) =>
            transitions.Add(new StateTransition(_guid.Create(), c.Id, ch, reason, at) { ActorName = actor, CorrelationId = $"seed-{c.ReferenceNumber}" });
        void Tl(string type, DateTime at, CaseVisibility vis, string? actor, string? descEn = null, string? descAr = null)
        {
            var (en, ar) = TimelineCatalog.TitleFor(type);
            timeline.Add(new CaseTimelineEvent(_guid.Create(), c.Id, type, vis, en, ar, at) { ActorName = actor, DescriptionEn = descEn, DescriptionAr = descAr ?? descEn });
        }

        Tl(TimelineCatalog.RequestReceived, t, CaseVisibility.Citizen, null, $"Reference {c.ReferenceNumber}. The National Operations Centre has been alerted.",
            $"الرقم المرجعي {c.ReferenceNumber}. تم تنبيه مركز العمليات الوطني.");
        await _locations.InsertAsync(new CaseLocation(_guid.Create(), c.Id, c.Latitude, c.Longitude, c.LocationAccuracyMeters, c.LocationText, CaseLocationSource.Gps, t));
        AddSla("SLA-PERSIST", c, t.AddSeconds(-1), t, null);

        var ackPolicy = s.Priority == CasePriority.Critical ? "SLA-ACK-CRIT" : "SLA-ACK";
        if (s.Cancelled)
        {
            var at = t.AddMinutes(2);
            c.SetCancellationReason(s.Description);
            Tr(c.ChangeStatus(EmergencyCaseStatus.Cancelled, at), at, citizen.FullNameEn, "Accidental request");
            Tl(TimelineCatalog.Cancelled, at, CaseVisibility.Citizen, citizen.FullNameEn, "Request sent by mistake.", "تم إرسال الطلب بالخطأ.");
            AddSla(ackPolicy, c, t, null, null, cancelled: true);
            await PersistAsync(c, transitions, timeline);
            return;
        }

        if (s.Stage == Stage.New)
        {
            // Unacknowledged: SLA already breached and escalated (seeded breach examples).
            var breachAt = t.AddSeconds(_policyByCode[ackPolicy].TargetSeconds);
            AddSla(ackPolicy, c, t, null, breachAt);
            await AddEscalationAsync(c, $"SLA breached: {_policyByCode[ackPolicy].NameEn}", breachAt);
            AddSla("SLA-CONTACT", c, t, null, t.AddSeconds(180));
            Tl(TimelineCatalog.SlaBreached, breachAt, CaseVisibility.Internal, null, $"{_policyByCode[ackPolicy].NameEn} – target exceeded; escalated to operations supervisors.");
            await PersistAsync(c, transitions, timeline);
            return;
        }

        // Acknowledge
        t = t.AddSeconds(s.LateAcknowledgement ? 150 : _rng.Next(15, 50));
        Tr(c.ChangeStatus(EmergencyCaseStatus.Acknowledged, t), t, ops.Name);
        Tl(TimelineCatalog.Acknowledged, t, CaseVisibility.Citizen, ops.Name);
        AddSla(ackPolicy, c, s.ReportedAt, t, null);
        if (s.Stage == Stage.Acknowledged)
        {
            AddSla("SLA-CONTACT", c, s.ReportedAt, null, s.ReportedAt.AddSeconds(180));
            await AddEscalationAsync(c, "SLA breached: Initial citizen contact", s.ReportedAt.AddSeconds(180));
            await PersistAsync(c, transitions, timeline);
            return;
        }

        // Assign
        t = t.AddSeconds(_rng.Next(20, 90));
        c.AssignOfficer(ops.Id, ops.Name, t);
        Tr(c.ChangeStatus(EmergencyCaseStatus.Assigned, t), t, supervisor.Name);
        Tl(TimelineCatalog.Assigned, t, CaseVisibility.Citizen, supervisor.Name, $"Case officer: {ops.Name}", $"مسؤول الحالة: {ops.Name}");
        await _assignments.InsertAsync(new CaseAssignment(_guid.Create(), c.Id, ops.Id, ops.Name, t) { AssignedByUserId = supervisor.Id, AssignedByName = supervisor.Name });

        // Contact citizen
        t = t.AddSeconds(_rng.Next(30, 120));
        c.RecordCitizenContact(t);
        Tl(TimelineCatalog.CitizenContacted, t, CaseVisibility.Citizen, ops.Name, "Via Phone. Location and condition confirmed.");
        AddSla("SLA-CONTACT", c, s.ReportedAt, t, null);
        if (s.Stage == Stage.Assigned)
        {
            c = await FinishActiveAsync(c, s, transitions, timeline, t);
            return;
        }
        Tr(c.ChangeStatus(EmergencyCaseStatus.InProgress, t), t, ops.Name, "First operational action");

        // Coverage
        t = t.AddMinutes(_rng.Next(1, 4));
        if (s.Ineligible)
        {
            Tr(c.ChangeCoverageStatus(CoverageVerificationStatus.Ineligible, "No active programme coverage at the time of the emergency (no recorded departure from Saudi Arabia)."), t, ops.Name);
            Tl(TimelineCatalog.CoverageIneligible, t, CaseVisibility.Citizen, ops.Name, "Your emergency is still being handled while coverage is reviewed.", "يستمر التعامل مع حالتك الطارئة أثناء مراجعة التغطية.");
            await SeedExceptionalAsync(c, s, t, ops);
            c = await FinishActiveAsync(c, s, transitions, timeline, t);
            return;
        }
        Tr(c.ChangeCoverageStatus(CoverageVerificationStatus.Eligible, $"Active coverage {coverage?.CertificateNumber} with {insurer.NameEn}."), t, ops.Name);
        Tl(TimelineCatalog.CoverageEligible, t, CaseVisibility.Citizen, ops.Name, coverage?.CertificateNumber);
        if (s.Stage == Stage.CoverageVerified)
        {
            AddSla("SLA-REFER", c, s.ReportedAt, null, s.ReportedAt.AddSeconds(300));
            c = await FinishActiveAsync(c, s, transitions, timeline, t);
            return;
        }

        // Referral
        t = t.AddMinutes(_rng.Next(1, 3));
        Tr(c.Refer(insurer.Id, t), t, ops.Name);
        Tl(TimelineCatalog.ReferredToInsurer, t, CaseVisibility.Citizen, ops.Name, insurer.NameEn, insurer.NameAr);
        AddSla("SLA-REFER", c, s.ReportedAt, t, null);
        var referredAt = t;
        if (s.Stage == Stage.Referred)
        {
            if (s.InsurerAckBreach)
            {
                var due = referredAt.AddSeconds(600);
                AddSla("SLA-INS-ACK", c, referredAt, null, due);
                await AddEscalationAsync(c, "SLA breached: Insurance acknowledgement", due, insurer.OrganizationId);
            }
            else
            {
                // Recent referral still within target.
                c.SetPriority(c.Priority);
            }
            c = await FinishActiveAsync(c, s, transitions, timeline, t);
            return;
        }

        t = t.AddMinutes(_rng.Next(2, 9));
        var extRef = $"{insurer.Code}-CLM-{_rng.Next(100000, 999999)}";
        c.ExternalInsurerReference = extRef;
        Tr(c.ChangeReferral(InsuranceReferralStatus.Acknowledged, t), t, $"{insurer.NameEn}");
        Tl(TimelineCatalog.InsurerAcknowledged, t, CaseVisibility.Citizen, insurer.NameEn, $"Insurer reference {extRef}");
        AddSla("SLA-INS-ACK", c, referredAt, t, null);
        if (s.Stage == Stage.InsurerAcknowledged) { c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        t = t.AddMinutes(_rng.Next(5, 30));
        Tr(c.ChangeReferral(InsuranceReferralStatus.Accepted, t), t, insurer.NameEn);
        Tl(TimelineCatalog.InsurerAccepted, t, CaseVisibility.Citizen, insurer.NameEn);
        if (s.Stage == Stage.InsurerAccepted) { c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        // Hospital
        t = t.AddMinutes(_rng.Next(10, 40));
        c.SetHospital(hospital.Id);
        Tr(c.ChangeTreatmentStatus(TreatmentStatus.HospitalIdentified), t, ops.Name);
        Tl(TimelineCatalog.HospitalIdentified, t, CaseVisibility.Citizen, ops.Name, $"{hospital.NameEn}, {hospital.City}", $"{hospital.NameAr}، {hospital.City}");
        var admission = new HospitalAdmission(_guid.Create(), c.Id, hospital.Id, t);
        t = t.AddMinutes(_rng.Next(10, 50));
        admission.Status = HospitalAdmissionStatus.Accepted;
        admission.RespondedAt = t;
        admission.Ward = "Emergency Department";
        Tr(c.ChangeTreatmentStatus(TreatmentStatus.Accepted), t, hospital.NameEn);
        Tl(TimelineCatalog.HospitalAccepted, t, CaseVisibility.Citizen, hospital.NameEn, hospital.NameEn, hospital.NameAr);
        if (s.Stage == Stage.HospitalAccepted) { await _admissions.InsertAsync(admission); c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        // GOP
        t = t.AddMinutes(_rng.Next(5, 30));
        var amount = place.Currency switch { "EUR" => 18_000m, "GBP" => 15_000m, "USD" => 30_000m, "TRY" => 450_000m, "AED" => 60_000m, "EGP" => 600_000m, _ => 400_000m };
        amount = Math.Round(amount * (decimal)(0.6 + _rng.NextDouble()), 0);
        var gop = new GuaranteeOfPayment(_guid.Create(), await _references.NextGopReferenceAsync(), c.Id, c.ReferenceNumber, insurer.Id, hospital.Id, amount,
            place.Currency, "Emergency department, imaging, inpatient stay up to 5 days", ops.Id, t);
        Tr(c.ChangeGopStatus(GopStatus.Requested), t, ops.Name, $"GOP {gop.Reference} requested");
        Tl(TimelineCatalog.GopRequested, t, CaseVisibility.Citizen, ops.Name, gop.Reference, gop.Reference);
        if (s.Stage == Stage.GopRequested)
        {
            await _admissions.InsertAsync(admission);
            await _gops.InsertAsync(gop);
            c = await FinishActiveAsync(c, s, transitions, timeline, t);
            return;
        }

        t = t.AddMinutes(_rng.Next(20, 120));
        gop.Approve(amount, place.Currency, t);
        Tr(c.ChangeGopStatus(GopStatus.Approved), t, insurer.NameEn);
        gop.Issue(t, t.AddDays(30), null, $"{insurer.NameEn} claims desk", t);
        gop.ExternalReference = $"{insurer.Code}-GOP-{_rng.Next(10000, 99999)}";
        Tr(c.ChangeGopStatus(GopStatus.Issued), t, insurer.NameEn);
        Tl(TimelineCatalog.GopIssued, t, CaseVisibility.Citizen, insurer.NameEn, $"{gop.Reference} – valid until {gop.ValidUntil:yyyy-MM-dd}");
        await _gops.InsertAsync(gop);

        // Admission / treatment
        t = t.AddMinutes(_rng.Next(10, 60));
        admission.Status = HospitalAdmissionStatus.Admitted;
        admission.AdmittedAt = t;
        Tr(c.ChangeTreatmentStatus(TreatmentStatus.Admitted), t, hospital.NameEn);
        Tl(TimelineCatalog.PatientAdmitted, t, CaseVisibility.Citizen, hospital.NameEn);
        if (s.Stage == Stage.GopIssued) { await _admissions.InsertAsync(admission); c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        t = t.AddMinutes(_rng.Next(30, 120));
        Tr(c.ChangeTreatmentStatus(TreatmentStatus.UnderTreatment), t, hospital.NameEn);
        Tl(TimelineCatalog.TreatmentStarted, t, CaseVisibility.Citizen, hospital.NameEn);

        if (s.Evac != EvacStage.None)
        {
            t = await SeedEvacuationAsync(c, s, t, transitions, timeline, ops);
        }

        if (s.Stage == Stage.UnderTreatment) { await _admissions.InsertAsync(admission); c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        t = t.AddHours(_rng.Next(12, 72));
        admission.Status = HospitalAdmissionStatus.Discharged;
        admission.DischargedAt = t;
        Tr(c.ChangeTreatmentStatus(TreatmentStatus.Discharged), t, hospital.NameEn);
        Tl(TimelineCatalog.PatientDischarged, t, CaseVisibility.Citizen, hospital.NameEn);
        await _admissions.InsertAsync(admission);
        if (s.Stage == Stage.Discharged) { c = await FinishActiveAsync(c, s, transitions, timeline, t); return; }

        // Resolve / close
        t = t.AddHours(_rng.Next(1, 6));
        c.SetResolution("Treatment completed; citizen discharged and travelling as planned.");
        Tr(c.ChangeStatus(EmergencyCaseStatus.Resolved, t), t, ops.Name, c.ResolutionSummary);
        Tl(TimelineCatalog.Resolved, t, CaseVisibility.Citizen, ops.Name, c.ResolutionSummary);
        if (s.Stage == Stage.Closed)
        {
            t = t.AddHours(_rng.Next(12, 48));
            Tr(c.ChangeStatus(EmergencyCaseStatus.Closed, t), t, supervisor.Name);
            Tl(TimelineCatalog.Closed, t, CaseVisibility.Citizen, supervisor.Name);
        }
        AddSla(s.Priority == CasePriority.Critical ? "SLA-UPD-CRIT" : "SLA-UPD", c, s.ReportedAt.AddMinutes(5), s.ReportedAt.AddMinutes(_rng.Next(10, 25)), null);
        await PersistAsync(c, transitions, timeline);
        if (citizen.UserId.HasValue)
        {
            await _notifications.InsertAsync(new Notification(_guid.Create(), citizen.UserId.Value, NotificationTemplates.CaseResolved, t)
            {
                TitleEn = "Case resolved", TitleAr = "تم حل الحالة", BodyEn = $"Your case {c.ReferenceNumber} was resolved.", BodyAr = $"تم حل حالتك {c.ReferenceNumber}.",
                CaseId = c.Id, CaseReference = c.ReferenceNumber, IsRead = true, Severity = "success"
            });
        }
    }

    /// <summary>Active cases: keep the recurring update obligation running from "now" so the live SLA engine does not mass-breach on start-up.</summary>
    private async Task<EmergencyCase> FinishActiveAsync(EmergencyCase c, CaseSpec s, List<StateTransition> transitions, List<CaseTimelineEvent> timeline, DateTime lastAt)
    {
        var code = c.Priority == CasePriority.Critical ? "SLA-UPD-CRIT" : "SLA-UPD";
        var policy = _policyByCode[code];
        var start = _now.AddMinutes(-_rng.Next(1, 10));
        await _sla.InsertAsync(new SlaInstance(_guid.Create(), c.Id, policy, start, 1));
        c.RecordCitizenUpdate(lastAt);
        if (s.Evac is not EvacStage.None and not EvacStage.Completed)
        {
            await _sla.InsertAsync(new SlaInstance(_guid.Create(), c.Id, _policyByCode["SLA-EVAC-UPD"], _now.AddMinutes(-_rng.Next(1, 10)), 1));
        }
        await PersistAsync(c, transitions, timeline);
        return c;
    }

    private async Task PersistAsync(EmergencyCase c, List<StateTransition> transitions, List<CaseTimelineEvent> timeline)
    {
        await _cases.InsertAsync(c, autoSave: true);
        await _transitions.InsertManyAsync(transitions);
        await _timeline.InsertManyAsync(timeline);
        foreach (var inst in _pendingSla) { inst.CaseId = c.Id; await _sla.InsertAsync(inst); }
        _pendingSla.Clear();
    }

    private readonly List<SlaInstance> _pendingSla = new();

    private void AddSla(string code, EmergencyCase c, DateTime start, DateTime? metAt, DateTime? breachedAt, bool cancelled = false)
    {
        var p = _policyByCode[code];
        var inst = new SlaInstance(_guid.Create(), c.Id, p, start, 1);
        if (cancelled) inst.Status = SlaInstanceStatus.Cancelled;
        else if (metAt.HasValue)
        {
            inst.Meet(metAt.Value);
            if (inst.ElapsedSeconds > p.TargetSeconds) { inst.Status = SlaInstanceStatus.Breached; inst.BreachedAt = start.AddSeconds(p.TargetSeconds); }
        }
        else if (breachedAt.HasValue)
        {
            inst.Status = SlaInstanceStatus.Breached;
            inst.BreachedAt = breachedAt;
        }
        _pendingSla.Add(inst);
    }

    private async Task AddEscalationAsync(EmergencyCase c, string reason, DateTime at, Guid? targetOrg = null)
    {
        await _escalations.InsertAsync(new Escalation(_guid.Create(), c.Id, EscalationType.SlaBreach, $"{reason} (case {c.ReferenceNumber})", at)
        {
            TargetRole = MaakomRoles.OperationsSupervisor, TargetOrganizationId = targetOrg
        });
    }

    private async Task SeedExceptionalAsync(EmergencyCase c, CaseSpec s, DateTime t, (Guid Id, string Name) ops)
    {
        t = t.AddMinutes(15);
        var req = new ExceptionalCoverageRequest(_guid.Create(), await _references.NextExceptionalReferenceAsync(), c.Id, c.ReferenceNumber,
            "Citizen travelled without a recorded departure; life-threatening emergency.",
            "The patient requires urgent surgery. The family reports the departure was not captured. Recommend ex-gratia support pending verification.",
            35_000m, "EUR", ops.Id, ops.Name, t);
        await Tr(c.ChangeCoverageStatus(CoverageVerificationStatus.UnderReview, $"Exceptional coverage requested ({req.Reference})"), t, ops.Name);
        var approver = _staff["exceptional.approver"];
        switch (s.Exceptional)
        {
            case ExceptionalRequestStatus.Approved:
                req.Approve(approver.Id, approver.Name, "Life-threatening emergency with credible travel evidence.", 30_000m, "AUTH-DEMO-2026-117", "Not defined – subject to future authorisation", t.AddHours(3));
                await Tr(c.ChangeCoverageStatus(CoverageVerificationStatus.ExceptionalApproval, "Exceptional approval granted"), t.AddHours(3), approver.Name);
                break;
            case ExceptionalRequestStatus.Rejected:
                req.Reject(approver.Id, approver.Name, "Treatment was planned before travel (excluded).", t.AddHours(5));
                await Tr(c.ChangeCoverageStatus(CoverageVerificationStatus.Ineligible, "Exceptional request rejected"), t.AddHours(5), approver.Name);
                break;
        }
        await _exceptional.InsertAsync(req);

        async Task Tr(StateChange change, DateTime at, string actor) =>
            await _transitions.InsertAsync(new StateTransition(_guid.Create(), c.Id, change, null, at) { ActorName = actor, CorrelationId = $"seed-{c.ReferenceNumber}" });
    }

    private async Task<DateTime> SeedEvacuationAsync(EmergencyCase c, CaseSpec s, DateTime t, List<StateTransition> transitions, List<CaseTimelineEvent> timeline, (Guid Id, string Name) ops)
    {
        var place = Places[s.PlaceIndex];
        var reviewer = _staff["medical.reviewer"];
        var coordinator = _staff["evac.coordinator"];
        void Tl(string type, DateTime at, string? actor, string? desc = null)
        {
            var (en, ar) = TimelineCatalog.TitleFor(type);
            timeline.Add(new CaseTimelineEvent(_guid.Create(), c.Id, type, CaseVisibility.Citizen, en, ar, at) { ActorName = actor, DescriptionEn = desc, DescriptionAr = desc });
        }
        void Tr(StateChange ch, DateTime at, string actor) => transitions.Add(new StateTransition(_guid.Create(), c.Id, ch, null, at) { ActorName = actor });

        t = t.AddHours(2);
        var e = new MedicalEvacuation(_guid.Create(), c.Id, "Continuation of care in Saudi Arabia after stabilisation.", TransportMode.AirAmbulance, true, t)
        {
            DepartureLocation = $"{_hospitalByCode[place.Hospital].NameEn}, {place.City}", DepartureCountryCode = place.Country
        };
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.Requested), t, coordinator.Name);
        Tl(TimelineCatalog.EvacuationRequested, t, coordinator.Name);
        e.PublishUpdate("Evacuation requested; awaiting medical assessment.", t);
        if (s.Evac == EvacStage.Requested) { await _evacuations.InsertAsync(e); return t; }

        t = t.AddHours(1);
        e.MoveTo(EvacuationStatus.MedicalReview);
        e.StartMedicalAssessment();
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.MedicalReview), t, reviewer.Name);
        Tl(TimelineCatalog.MedicalAssessmentStarted, t, reviewer.Name);
        e.PublishUpdate("Medical assessment in progress.", t);
        if (s.Evac == EvacStage.MedicalReview) { await _evacuations.InsertAsync(e); return t; }

        t = t.AddHours(3);
        e.RecordFitToFly(FitToFlyDecision.FitToFlyWithMedicalEscort);
        await _clearances.InsertAsync(new MedicalClearance(_guid.Create(), e.Id, c.Id, FitToFlyDecision.FitToFlyWithMedicalEscort, "Dr. Pierre Laurent (treating physician, fictional)", t, reviewer.Id)
        {
            ClinicianLicense = "DEMO-FR-88231", ClinicianOrganization = _hospitalByCode[place.Hospital].NameEn, Conditions = "Oxygen on board; stretcher; physician escort"
        });
        Tl(TimelineCatalog.MedicalClearanceCompleted, t, reviewer.Name, "Fit to fly with medical escort – decision by the treating physician (recorded by authorised medical reviewer)");
        e.RecordFinancialApproval(FinancialApprovalStatus.Approved, $"FIN-{_rng.Next(1000, 9999)}", "Insurer claims desk", t.AddMinutes(30));
        t = t.AddMinutes(30);
        e.MoveTo(EvacuationStatus.Approved);
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.Approved), t, coordinator.Name);
        Tl(TimelineCatalog.EvacuationApproved, t, coordinator.Name);
        var provider = (await _providers.GetListAsync()).OrderBy(p => p.Code).ElementAt(s.PlaceIndex % 4);
        e.AssignProvider(provider.Id, $"{provider.Code}-{_rng.Next(1000, 9999)}");
        Tl(TimelineCatalog.EvacuationProviderAssigned, t, coordinator.Name, provider.NameEn);
        var receiving = _hospitalByCode[s.PlaceIndex % 2 == 0 ? "SA-RUH-01" : "SA-JED-01"];
        e.ConfirmReceivingHospital(receiving.Id, t);
        e.Destination = $"{receiving.NameEn}, {receiving.City}";
        Tl(TimelineCatalog.ReceivingHospitalConfirmed, t, coordinator.Name, receiving.NameEn);
        e.PublishUpdate("Medical evacuation approved; transport planning in progress.", t);
        if (s.Evac == EvacStage.Approved) { await _evacuations.InsertAsync(e); return t; }

        var dep = s.Evac == EvacStage.Completed ? t.AddHours(10) : _now.AddHours(s.Evac == EvacStage.Scheduled ? 14 : -3);
        e.AddSegment(_guid.Create(), TransportMode.GroundAmbulance, _hospitalByCode[place.Hospital].NameEn, place.Country, $"{place.City} airport", place.Country, dep, dep.AddMinutes(50), "GA-01", true);
        e.AddSegment(_guid.Create(), TransportMode.AirAmbulance, $"{place.City} airport", place.Country, "King Khalid International Airport (RUH)", "SA", dep.AddHours(1.5), dep.AddHours(7.5), $"{provider.Code}-FLT-{_rng.Next(100, 999)}", true);
        e.AddSegment(_guid.Create(), TransportMode.GroundAmbulance, "King Khalid International Airport (RUH)", "SA", receiving.NameEn, "SA", dep.AddHours(8), dep.AddHours(8.75), "GA-02", true);
        t = t.AddHours(1);
        e.MoveTo(EvacuationStatus.Scheduled);
        e.MarkSegmentsScheduled();
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.Scheduled), t, coordinator.Name);
        Tl(TimelineCatalog.EvacuationScheduled, t, coordinator.Name, $"Estimated departure {e.EstimatedDeparture:yyyy-MM-dd HH:mm} UTC");
        e.PublishUpdate($"Evacuation scheduled. Estimated departure {e.EstimatedDeparture:yyyy-MM-dd HH:mm} UTC.", t);
        if (s.Evac == EvacStage.Scheduled) { await _evacuations.InsertAsync(e); return t; }

        t = dep;
        e.MoveTo(EvacuationStatus.InTransit);
        e.RecordMilestone(EvacuationMilestone.PatientPickedUp, t);
        e.Segments[0].Status = EvacuationSegmentStatus.Completed;
        e.Segments[0].ActualDeparture = t;
        e.Segments[0].ActualArrival = t.AddMinutes(50);
        e.Segments[1].Status = EvacuationSegmentStatus.InProgress;
        e.Segments[1].ActualDeparture = t.AddHours(1.5);
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.InTransit), t, provider.NameEn);
        Tl(TimelineCatalog.PatientPickedUp, t, provider.NameEn);
        Tl(TimelineCatalog.EvacuationInTransit, t.AddHours(1.5), provider.NameEn, "Air ambulance departed.");
        e.PublishUpdate("Patient in transit to Saudi Arabia.", t.AddHours(1.5));
        if (s.Evac == EvacStage.InTransit) { await _evacuations.InsertAsync(e); return t; }

        t = t.AddHours(8);
        foreach (var seg in e.Segments) { seg.Status = EvacuationSegmentStatus.Completed; seg.ActualArrival ??= t; }
        e.MoveTo(EvacuationStatus.Arrived);
        e.RecordMilestone(EvacuationMilestone.ArrivedInSaudiArabia, t);
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.Arrived), t, provider.NameEn);
        Tl(TimelineCatalog.ArrivedInSaudiArabia, t, provider.NameEn);
        t = t.AddHours(1);
        e.RecordMilestone(EvacuationMilestone.ReceivingHospitalHandover, t);
        e.MoveTo(EvacuationStatus.Completed);
        e.RecordMilestone(EvacuationMilestone.Completed, t);
        Tr(c.ChangeEvacuationStatus(EvacuationStatus.Completed), t, coordinator.Name);
        Tl(TimelineCatalog.EvacuationCompleted, t, coordinator.Name);
        e.PublishUpdate("Medical evacuation completed.", t);
        await _evacuations.InsertAsync(e);
        return t;
    }

    private async Task SeedUnidentifiedEmbassyCaseAsync()
    {
        var embassyOrg = await _orgs.FirstAsync(o => o.Code == "EMB-GB");
        var officer = _staff["embassy.london"];
        var t = _now.AddHours(-5);
        var c = new EmergencyCase(_guid.Create(), await _references.NextCaseReferenceAsync(), CaseSource.Embassy, "GB", "Unidentified patient", EmergencyCategory.Trauma, CasePriority.Critical, t);
        c.SetReporter(officer.Id, embassyOrg.Id, $"seed-{Guid.NewGuid():N}", null);
        c.SetPatient(null, null, "Unidentified patient", true, true);
        c.UnidentifiedDescription = "Adult male, approx. 40 years, Saudi passport reported by hotel staff (passport not yet seen).";
        c.Description = "Unconscious after a fall at a hotel in Manchester; admitted to ICU.";
        c.SetLocation(53.479, -2.245, null, "Manchester city centre hotel", "Manchester");
        c.SetEmbassy(embassyOrg.Id);
        var hospital = _hospitalByCode["GB-MAN-01"];
        c.SetHospital(hospital.Id);
        var transitions = new List<StateTransition>
        {
            new(_guid.Create(), c.Id, c.ChangeTreatmentStatus(TreatmentStatus.Admitted), "Patient already admitted when the case was registered", t) { ActorName = officer.Name }
        };
        var timeline = new List<CaseTimelineEvent>();
        var (en, ar) = TimelineCatalog.TitleFor(TimelineCatalog.CaseCreatedByEmbassy);
        timeline.Add(new CaseTimelineEvent(_guid.Create(), c.Id, TimelineCatalog.CaseCreatedByEmbassy, CaseVisibility.Citizen, en, ar, t) { ActorName = officer.Name });
        var ack = t.AddSeconds(40);
        transitions.Add(new StateTransition(_guid.Create(), c.Id, c.ChangeStatus(EmergencyCaseStatus.Acknowledged, ack), null, ack) { ActorName = _staff["ops.officer"].Name });
        (en, ar) = TimelineCatalog.TitleFor(TimelineCatalog.Acknowledged);
        timeline.Add(new CaseTimelineEvent(_guid.Create(), c.Id, TimelineCatalog.Acknowledged, CaseVisibility.Citizen, en, ar, ack) { ActorName = _staff["ops.officer"].Name });
        await _admissions.InsertAsync(new HospitalAdmission(_guid.Create(), c.Id, hospital.Id, t) { Status = HospitalAdmissionStatus.Admitted, AdmittedAt = t, RespondedAt = t, Ward = "Intensive Care Unit" });
        AddSla("SLA-ACK-CRIT", c, t, ack, null);
        await PersistAsync(c, transitions, timeline);
        await _sla.InsertAsync(new SlaInstance(_guid.Create(), c.Id, _policyByCode["SLA-CONTACT"], _now.AddMinutes(-1), 1));
    }

    private async Task SeedPersonaExtrasAsync(Citizen faisal, Citizen sara)
    {
        var faisalCase = await _cases.FirstAsync(c => c.CitizenId == faisal.Id);
        var conv = new Conversation(_guid.Create(), faisalCase.Id, ConversationType.CitizenOperations) { LastMessageAt = _now.AddHours(-20) };
        await _conversations.InsertAsync(conv);
        var officer = _staff["ops.officer"];
        var msgs = new (bool FromCitizen, string Text, int HoursAgo)[]
        {
            (true, "I fell off my bike, my shoulder hurts a lot. I am near Hyde Park Corner.", 25),
            (false, "We have your location. Please stay where you are; an ambulance has been requested through local services (999). Are you able to move your arm?", 25),
            (true, "Not really. A passer-by called 999, paramedics are here now.", 24),
            (false, "Thames Royal Infirmary has accepted you. Your insurer Najd Care Assurance is handling the costs directly.", 20)
        };
        foreach (var m in msgs)
        {
            await _messages.InsertAsync(new Message(_guid.Create(), conv.Id, faisalCase.Id, m.FromCitizen ? faisal.FullNameEn : officer.Name,
                m.FromCitizen ? ParticipantKind.Citizen : ParticipantKind.Operations, MessageType.Text, _now.AddHours(-m.HoursAgo))
            {
                SenderUserId = m.FromCitizen ? faisal.UserId : officer.Id, Body = m.Text, DeliveredAt = _now.AddHours(-m.HoursAgo).AddSeconds(5),
                ReadAt = _now.AddHours(-m.HoursAgo).AddMinutes(1)
            });
        }
        await _notes.InsertAsync(new CaseNote(_guid.Create(), faisalCase.Id, "Citizen calm and cooperative. Paramedics on scene confirmed possible clavicle fracture.", CaseVisibility.Internal) { AuthorName = officer.Name });

        if (sara.UserId.HasValue)
        {
            await _notifications.InsertAsync(new Notification(_guid.Create(), sara.UserId.Value, NotificationTemplates.CoverageActivated, _now.AddDays(-3))
            {
                TitleEn = "Travel coverage activated", TitleAr = "تم تفعيل التغطية أثناء السفر",
                BodyEn = "Your demonstration emergency coverage is active for your trip to France with Gulf Shield Insurance (fictional).",
                BodyAr = "تم تفعيل التغطية التجريبية للطوارئ لرحلتك إلى فرنسا مع درع الخليج للتأمين (افتراضية).", Severity = "success"
            });
        }
    }
}
