using Maakom.Cases;
using Maakom.Content;
using Maakom.Embassies;
using Maakom.Evacuation;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Reference;
using Maakom.Sla;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;

namespace Maakom.Data;

/// <summary>
/// Reference and configuration data. Every organisation, insurer, hospital and provider is FICTIONAL; embassy contact details
/// are placeholders. Policy benefits, limits and SLA targets are demonstration configuration only.
/// </summary>
public class ReferenceDataSeeder : ITransientDependency
{
    public static class Codes
    {
        public const string Noc = "NOC";
        public const string Governance = "GOV";
        public const string PlatformAdmin = "ADM";
        public const string Gsi = "GSI";
        public const string Nca = "NCA";
        public const string Rst = "RST";
        public const string Gap = "GAP";
        public const string Mas = "MAS";
        public const string Ean = "EAN";
    }

    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<Organization, Guid> _orgs;
    private readonly IRepository<Jurisdiction, Guid> _jurisdictions;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<Embassy, Guid> _embassies;
    private readonly IRepository<TransportProvider, Guid> _providers;
    private readonly IRepository<SlaPolicy, Guid> _sla;
    private readonly IRepository<NotificationTemplate, Guid> _templates;
    private readonly IRepository<ContentArticle, Guid> _content;
    private readonly IRepository<ExchangeRate, Guid> _rates;
    private readonly IGuidGenerator _guid;

    public ReferenceDataSeeder(IRepository<Country, string> countries, IRepository<Organization, Guid> orgs, IRepository<Jurisdiction, Guid> jurisdictions,
        IRepository<InsuranceCompany, Guid> insurers, IRepository<InsurancePolicy, Guid> policies, IRepository<Hospital, Guid> hospitals,
        IRepository<Embassy, Guid> embassies, IRepository<TransportProvider, Guid> providers, IRepository<SlaPolicy, Guid> sla,
        IRepository<NotificationTemplate, Guid> templates, IRepository<ContentArticle, Guid> content, IRepository<ExchangeRate, Guid> rates, IGuidGenerator guid)
    {
        _countries = countries;
        _orgs = orgs;
        _jurisdictions = jurisdictions;
        _insurers = insurers;
        _policies = policies;
        _hospitals = hospitals;
        _embassies = embassies;
        _providers = providers;
        _sla = sla;
        _templates = templates;
        _content = content;
        _rates = rates;
        _guid = guid;
    }

    public async Task SeedAsync()
    {
        await SeedCountriesAsync();
        await SeedOrganizationsAsync();
        await SeedPolicyAsync();
        await SeedHospitalsAsync();
        await SeedProvidersAsync();
        await SeedSlaPoliciesAsync();
        await SeedTemplatesAsync();
        await SeedContentAsync();
        await SeedRatesAsync();
    }

    private async Task SeedCountriesAsync()
    {
        if (await _countries.AnyAsync()) return;
        var list = new[]
        {
            new Country("SA", "Saudi Arabia", "المملكة العربية السعودية", "Asia/Riyadh", "911", "SAR", 24.71, 46.68) { AmbulanceNumber = "997", PoliceNumber = "999" },
            new Country("FR", "France", "فرنسا", "Europe/Paris", "112", "EUR", 46.6, 2.4) { AmbulanceNumber = "15", PoliceNumber = "17" },
            new Country("GB", "United Kingdom", "المملكة المتحدة", "Europe/London", "999", "GBP", 52.5, -1.5) { AmbulanceNumber = "999", PoliceNumber = "999" },
            new Country("TR", "Türkiye", "تركيا", "Europe/Istanbul", "112", "TRY", 39.0, 35.2) { AmbulanceNumber = "112", PoliceNumber = "112" },
            new Country("US", "United States", "الولايات المتحدة", "America/New_York", "911", "USD", 39.8, -98.6) { AmbulanceNumber = "911", PoliceNumber = "911" },
            new Country("DE", "Germany", "ألمانيا", "Europe/Berlin", "112", "EUR", 51.2, 10.4) { AmbulanceNumber = "112", PoliceNumber = "110" },
            new Country("AE", "United Arab Emirates", "الإمارات العربية المتحدة", "Asia/Dubai", "999", "AED", 24.3, 54.4) { AmbulanceNumber = "998", PoliceNumber = "999" },
            new Country("EG", "Egypt", "مصر", "Africa/Cairo", "123", "EGP", 26.8, 30.8) { AmbulanceNumber = "123", PoliceNumber = "122" },
            new Country("TH", "Thailand", "تايلاند", "Asia/Bangkok", "1669", "THB", 15.9, 100.9) { AmbulanceNumber = "1669", PoliceNumber = "191" },
            new Country("IT", "Italy", "إيطاليا", "Europe/Rome", "112", "EUR", 42.8, 12.6) { AmbulanceNumber = "118", PoliceNumber = "113" },
            new Country("ES", "Spain", "إسبانيا", "Europe/Madrid", "112", "EUR", 40.4, -3.7) { AmbulanceNumber = "112", PoliceNumber = "091" },
            new Country("CH", "Switzerland", "سويسرا", "Europe/Zurich", "112", "CHF", 46.8, 8.2) { AmbulanceNumber = "144", PoliceNumber = "117" },
            new Country("MY", "Malaysia", "ماليزيا", "Asia/Kuala_Lumpur", "999", "MYR", 4.2, 101.9) { AmbulanceNumber = "999", PoliceNumber = "999" },
            new Country("IE", "Ireland", "أيرلندا", "Europe/Dublin", "112", "EUR", 53.4, -8.2) { AmbulanceNumber = "112", PoliceNumber = "112" },
            new Country("AT", "Austria", "النمسا", "Europe/Vienna", "112", "EUR", 47.5, 14.6) { AmbulanceNumber = "144", PoliceNumber = "133" },
            new Country("MC", "Monaco", "موناكو", "Europe/Monaco", "112", "EUR", 43.74, 7.42) { AmbulanceNumber = "18", PoliceNumber = "17" }
        };
        foreach (var c in list)
        {
            c.TravelAdvisoryEn = "Keep your passport and the MA'AKOM app with you. In a life-threatening emergency call local emergency services first.";
            c.TravelAdvisoryAr = "احتفظ بجواز سفرك وتطبيق معكم. في الحالات المهددة للحياة اتصل بخدمات الطوارئ المحلية أولاً.";
            await _countries.InsertAsync(c);
        }
    }

    private async Task<Organization> OrgAsync(string code, string en, string ar, OrganizationType type, string? country, string? city, params string[] jurisdiction)
    {
        var org = await _orgs.FirstOrDefaultAsync(o => o.Code == code);
        if (org is not null) return org;
        org = new Organization(_guid.Create(), code, en, ar, type) { CountryCode = country, City = city, Email = $"{code.ToLowerInvariant()}@demo.maakom.invalid" };
        await _orgs.InsertAsync(org, autoSave: true);
        foreach (var j in jurisdiction) await _jurisdictions.InsertAsync(new Jurisdiction(_guid.Create(), org.Id, j));
        return org;
    }

    private async Task SeedOrganizationsAsync()
    {
        await OrgAsync(Codes.Noc, "National Operations Centre (demo)", "مركز العمليات الوطني (تجريبي)", OrganizationType.OperationsCenter, "SA", "Riyadh");
        await OrgAsync(Codes.Governance, "Programme Governance Office (demo)", "مكتب حوكمة البرنامج (تجريبي)", OrganizationType.Regulator, "SA", "Riyadh");
        await OrgAsync(Codes.PlatformAdmin, "MA'AKOM Platform Administration (demo)", "إدارة منصة معكم (تجريبي)", OrganizationType.PlatformAdministration, "SA", "Riyadh");

        var insurers = new (string Code, string En, string Ar, int Share, string Phone)[]
        {
            (Codes.Gsi, "Gulf Shield Insurance (fictional)", "درع الخليج للتأمين (افتراضية)", 40, "+966 11 000 0101"),
            (Codes.Nca, "Najd Care Assurance (fictional)", "نجد كير للتأمين (افتراضية)", 35, "+966 11 000 0202"),
            (Codes.Rst, "Red Sea Takaful (fictional)", "البحر الأحمر للتكافل (افتراضية)", 25, "+966 12 000 0303")
        };
        foreach (var i in insurers)
        {
            var org = await OrgAsync(i.Code, i.En, i.Ar, OrganizationType.InsuranceCompany, "SA", "Riyadh");
            if (!await _insurers.AnyAsync(x => x.Code == i.Code))
            {
                await _insurers.InsertAsync(new InsuranceCompany(_guid.Create(), org.Id, i.Code, i.En, i.Ar)
                {
                    PoolShare = i.Share, LicenseNumber = $"DEMO-LIC-{i.Code}", OperationsPhone = i.Phone, OperationsEmail = $"claims@{i.Code.ToLowerInvariant()}.demo.invalid"
                });
            }
        }

        await OrgAsync(Codes.Gap, "Global Assist Partners (fictional)", "شركاء المساعدة العالمية (افتراضية)", OrganizationType.AssistanceProvider, "FR", "Paris");
        await OrgAsync(Codes.Mas, "MedAssist Services (fictional)", "ميد أسيست للخدمات (افتراضية)", OrganizationType.AssistanceProvider, "GB", "London");
        await OrgAsync(Codes.Ean, "EuroAid Network (fictional)", "شبكة يورو إيد (افتراضية)", OrganizationType.AssistanceProvider, "DE", "Berlin");

        var embassies = new (string Code, string City, string CityAr, string Country, double Lat, double Lng, bool Consulate, string[] Jurisdiction)[]
        {
            ("EMB-FR", "Paris", "باريس", "FR", 48.873, 2.300, false, ["FR", "MC"]),
            ("EMB-GB", "London", "لندن", "GB", 51.507, -0.153, false, ["GB", "IE"]),
            ("EMB-DE", "Berlin", "برلين", "DE", 52.509, 13.356, false, ["DE", "AT"]),
            ("EMB-TR", "Ankara", "أنقرة", "TR", 39.893, 32.858, false, ["TR"]),
            ("CON-TR-IST", "Istanbul", "إسطنبول", "TR", 41.081, 29.011, true, ["TR"]),
            ("EMB-US", "Washington", "واشنطن", "US", 38.904, -77.057, false, ["US"]),
            ("EMB-AE", "Abu Dhabi", "أبوظبي", "AE", 24.460, 54.330, false, ["AE"]),
            ("CON-AE-DXB", "Dubai", "دبي", "AE", 25.236, 55.310, true, ["AE"]),
            ("EMB-EG", "Cairo", "القاهرة", "EG", 30.044, 31.224, false, ["EG"]),
            ("EMB-TH", "Bangkok", "بانكوك", "TH", 13.736, 100.553, false, ["TH"]),
            ("EMB-IT", "Rome", "روما", "IT", 41.920, 12.498, false, ["IT"]),
            ("EMB-ES", "Madrid", "مدريد", "ES", 40.442, -3.690, false, ["ES"]),
            ("EMB-CH", "Bern", "برن", "CH", 46.948, 7.447, false, ["CH"]),
            ("EMB-MY", "Kuala Lumpur", "كوالالمبور", "MY", 3.159, 101.712, false, ["MY"])
        };
        var n = 0;
        foreach (var e in embassies)
        {
            n++;
            var kindEn = e.Consulate ? "Consulate General" : "Embassy";
            var kindAr = e.Consulate ? "القنصلية العامة" : "السفارة";
            var org = await OrgAsync(e.Code, $"{kindEn} of Saudi Arabia – {e.City} (demo record)", $"{kindAr} السعودية – {e.CityAr} (سجل تجريبي)",
                OrganizationType.Embassy, e.Country, e.City, e.Jurisdiction);
            if (!await _embassies.AnyAsync(x => x.OrganizationId == org.Id))
            {
                await _embassies.InsertAsync(new Embassy(_guid.Create(), org.Id, org.NameEn, org.NameAr, e.Country, e.City)
                {
                    Address = $"Diplomatic district, {e.City} (placeholder address)",
                    Phone = $"+000 0000 {n:D4}",
                    EmergencyPhone = $"+000 0000 9{n:D3}",
                    Email = $"{e.Code.ToLowerInvariant()}@demo.maakom.invalid",
                    WorkingHours = "Sun–Thu 09:00–15:00 (placeholder)",
                    Latitude = e.Lat,
                    Longitude = e.Lng,
                    IsConsulate = e.Consulate,
                    IsFictionalContact = true
                });
            }
        }
    }

    private async Task SeedPolicyAsync()
    {
        if (await _policies.AnyAsync()) return;
        var p = new InsurancePolicy(_guid.Create(), "MKP-EMG-01", "MA'AKOM Emergency Travel Medical (demonstration)", "معكم للطوارئ الطبية أثناء السفر (تجريبي)", 500_000m, "SAR")
        {
            DescriptionEn = "Illustrative emergency-only coverage for Saudi citizens travelling abroad: unplanned emergencies, hospitalisation, evacuation and repatriation with direct settlement (GOP). Not an approved national insurance policy.",
            DescriptionAr = "تغطية توضيحية للطوارئ فقط للمواطنين المسافرين: الحالات الطارئة غير المخطط لها والتنويم والإخلاء والإعادة إلى المملكة مع التسوية المباشرة. ليست وثيقة تأمين وطنية معتمدة.",
            MaxTripDays = 90,
            ReturnGraceHours = 24,
            TerminationRule = CoverageTerminationRule.OnReturnToKingdom
        };
        var benefits = new (string Code, string En, string Ar, decimal? Limit)[]
        {
            ("HOSP", "Emergency hospitalisation", "التنويم الطارئ", 300_000m),
            ("OUTP", "Emergency outpatient treatment", "العلاج الطارئ في العيادات الخارجية", 20_000m),
            ("EVAC", "Medical evacuation", "الإخلاء الطبي", 250_000m),
            ("REPA", "Medical repatriation to Saudi Arabia", "الإعادة الطبية إلى المملكة", null),
            ("ESCO", "Medical escort", "المرافقة الطبية", null),
            ("TRAN", "Emergency medical transportation", "النقل الطبي الطارئ", 50_000m),
            ("DENT", "Emergency dental pain relief", "علاج آلام الأسنان الطارئة", 2_000m),
            ("GOP", "Direct settlement with providers (GOP)", "التسوية المباشرة مع مقدمي الخدمة", null)
        };
        var i = 0;
        foreach (var b in benefits)
            p.Benefits.Add(new CoverageBenefit(_guid.Create(), p.Id, b.Code, b.En, b.Ar, b.Limit, b.Limit.HasValue ? "SAR" : null) { SortOrder = ++i });
        p.Exclusions.Add(new CoverageExclusion(_guid.Create(), p.Id, "PLAN", "Planned or elective treatment", "العلاج المخطط أو الاختياري")
        { DescriptionEn = "Treatment that was planned before travel is outside the proposed core coverage.", DescriptionAr = "العلاج المخطط له قبل السفر خارج نطاق التغطية الأساسية المقترحة." });
        p.Exclusions.Add(new CoverageExclusion(_guid.Create(), p.Id, "CHRON", "Routine follow-up of chronic conditions", "المتابعة الروتينية للأمراض المزمنة"));
        p.Exclusions.Add(new CoverageExclusion(_guid.Create(), p.Id, "COSM", "Cosmetic procedures", "الإجراءات التجميلية"));
        p.Exclusions.Add(new CoverageExclusion(_guid.Create(), p.Id, "MATR", "Routine maternity care (complications reviewed case by case)", "رعاية الحمل الروتينية (تراجع المضاعفات حسب الحالة)", EmergencyCategory.Maternity));
        await _policies.InsertAsync(p);
    }

    private async Task SeedHospitalsAsync()
    {
        if (await _hospitals.AnyAsync()) return;
        var list = new (string Code, string En, string Ar, string Country, string City, double Lat, double Lng, bool KsaReceiving, string Spec)[]
        {
            ("FR-PAR-01", "Saint-Lumière University Hospital (fictional)", "مستشفى سان لوميير الجامعي (افتراضي)", "FR", "Paris", 48.8412, 2.3637, false, "Trauma, Cardiology, ICU"),
            ("FR-NCE-01", "Riviera Emergency Clinic (fictional)", "عيادة الريفييرا للطوارئ (افتراضية)", "FR", "Nice", 43.7031, 7.2661, false, "Emergency, Orthopaedics"),
            ("FR-PAR-02", "Hôpital Seine Rive Gauche (fictional)", "مستشفى ضفة السين اليسرى (افتراضي)", "FR", "Paris", 48.8380, 2.2740, false, "Neurology, Stroke unit"),
            ("GB-LON-01", "Thames Royal Infirmary (fictional)", "مستوصف التايمز الملكي (افتراضي)", "GB", "London", 51.4985, -0.1188, false, "Major trauma centre, ICU"),
            ("GB-MAN-01", "Northern Heart Institute (fictional)", "معهد الشمال للقلب (افتراضي)", "GB", "Manchester", 53.4631, -2.2273, false, "Cardiology"),
            ("TR-IST-01", "Bosphorus International Hospital (fictional)", "مستشفى البوسفور الدولي (افتراضي)", "TR", "Istanbul", 41.0606, 29.0100, false, "Emergency, Burns"),
            ("TR-ANT-01", "Antalya Coast Medical Centre (fictional)", "مركز ساحل أنطاليا الطبي (افتراضي)", "TR", "Antalya", 36.8874, 30.7071, false, "Trauma, Paediatrics"),
            ("US-NYC-01", "Hudson Valley Medical Center (fictional)", "مركز هدسون فالي الطبي (افتراضي)", "US", "New York", 40.7644, -73.9550, false, "Level I trauma, Cardiology"),
            ("US-HOU-01", "Gulf Coast Methodist Hospital (fictional)", "مستشفى ساحل الخليج (افتراضي)", "US", "Houston", 29.7100, -95.3990, false, "Cardiology, Oncology"),
            ("DE-MUC-01", "Isar Klinikum (fictional)", "مستشفى إيزار (افتراضي)", "DE", "Munich", 48.1366, 11.6010, false, "Neurology, ICU"),
            ("DE-BER-01", "Spree Charité Emergency (fictional)", "طوارئ شبريه (افتراضي)", "DE", "Berlin", 52.5260, 13.3770, false, "Emergency, Burns"),
            ("AE-DXB-01", "Creek Medical City (fictional)", "مدينة الخور الطبية (افتراضية)", "AE", "Dubai", 25.2300, 55.3200, false, "Emergency, Cardiology"),
            ("AE-AUH-01", "Corniche General Hospital (fictional)", "مستشفى الكورنيش العام (افتراضي)", "AE", "Abu Dhabi", 24.4700, 54.3700, false, "Trauma"),
            ("EG-CAI-01", "Nile Gardens Hospital (fictional)", "مستشفى حدائق النيل (افتراضي)", "EG", "Cairo", 30.0590, 31.2230, false, "Emergency, Internal medicine"),
            ("EG-SSH-01", "Red Sea Resort Clinic (fictional)", "عيادة منتجع البحر الأحمر (افتراضية)", "EG", "Sharm El Sheikh", 27.9158, 34.3299, false, "Diving medicine, Emergency"),
            ("TH-BKK-01", "Chao Phraya International Hospital (fictional)", "مستشفى تشاو فرايا الدولي (افتراضي)", "TH", "Bangkok", 13.7466, 100.5552, false, "Emergency, Infectious diseases"),
            ("TH-HKT-01", "Andaman Phuket Hospital (fictional)", "مستشفى أندامان بوكيت (افتراضي)", "TH", "Phuket", 7.8906, 98.3981, false, "Trauma, Diving medicine"),
            ("SA-RUH-01", "Riyadh National Receiving Hospital (fictional)", "مستشفى الرياض الوطني للاستقبال (افتراضي)", "SA", "Riyadh", 24.6890, 46.7050, true, "Receiving facility, ICU"),
            ("SA-JED-01", "Jeddah Coastal Medical City (fictional)", "مدينة جدة الساحلية الطبية (افتراضية)", "SA", "Jeddah", 21.5433, 39.1728, true, "Receiving facility, Trauma"),
            ("SA-DMM-01", "Eastern Province Specialist Hospital (fictional)", "مستشفى المنطقة الشرقية التخصصي (افتراضي)", "SA", "Dammam", 26.4207, 50.0888, true, "Receiving facility, Burns"),
            ("SA-MED-01", "Madinah Rehabilitation Centre (fictional)", "مركز المدينة للتأهيل (افتراضي)", "SA", "Madinah", 24.4672, 39.6111, true, "Rehabilitation")
        };
        var n = 0;
        foreach (var h in list)
        {
            n++;
            await _hospitals.InsertAsync(new Hospital(_guid.Create(), h.Code, h.En, h.Ar, h.Country, h.City, h.Lat, h.Lng)
            {
                Address = $"{h.City} (fictional address)",
                Phone = $"+000 1000 {n:D4}",
                IsPartner = n % 3 != 0,
                AcceptsGop = true,
                HasEmergencyDepartment = h.Code != "SA-MED-01",
                IsReceivingFacilityInKingdom = h.KsaReceiving,
                Specialties = h.Spec,
                IsFictional = true
            });
        }
    }

    private async Task SeedProvidersAsync()
    {
        if (await _providers.AnyAsync()) return;
        var list = new (string Code, string En, string Ar, TransportProviderType Type, string Countries)[]
        {
            ("SKYCARE", "SkyCare Air Ambulance (fictional)", "سكاي كير للإسعاف الجوي (افتراضية)", TransportProviderType.AirAmbulance, "FR,GB,DE,IT,ES,CH,TR"),
            ("FALCON", "Falcon Medevac (fictional)", "فالكون للإخلاء الطبي (افتراضية)", TransportProviderType.AirAmbulance, "AE,EG,TR,TH,MY"),
            ("MEDFLIGHT", "MedFlight Europe (fictional)", "ميد فلايت أوروبا (افتراضية)", TransportProviderType.MultiModal, "FR,GB,DE,AT,IE"),
            ("DESERTWINGS", "Desert Wings Air Ambulance (fictional)", "أجنحة الصحراء للإسعاف الجوي (افتراضية)", TransportProviderType.AirAmbulance, "US,GB,AE,SA"),
            ("CONTGROUND", "Continental Ground Ambulance (fictional)", "الإسعاف البري القاري (افتراضية)", TransportProviderType.GroundAmbulance, "FR,DE,IT,ES,CH,AT"),
            ("CAREESCORT", "CareEscort Medical Escorts (fictional)", "كير إسكورت للمرافقة الطبية (افتراضية)", TransportProviderType.MedicalEscort, "ALL")
        };
        foreach (var p in list)
        {
            var org = await OrgAsync($"EVP-{p.Code}", p.En, p.Ar, OrganizationType.EvacuationProvider, null, null);
            await _providers.InsertAsync(new TransportProvider(_guid.Create(), p.Code, p.En, p.Ar, p.Type)
            {
                OrganizationId = org.Id, CountriesServed = p.Countries, Phone = "+000 2000 0000", Email = $"ops@{p.Code.ToLowerInvariant()}.demo.invalid"
            });
        }
    }

    private async Task SeedSlaPoliciesAsync()
    {
        if (await _sla.AnyAsync()) return;
        async Task Add(string code, string en, string ar, SlaAction action, int seconds, CasePriority? applies = null, CasePriority? excludes = null, bool recurring = false, bool insurer = false)
        {
            await _sla.InsertAsync(new SlaPolicy(_guid.Create(), code, en, ar, action, seconds)
            {
                AppliesToPriority = applies, ExcludesPriority = excludes, IsRecurring = recurring, NotifyInsurer = insurer, WarningPercent = 75
            });
        }
        await Add("SLA-PERSIST", "Emergency request persistence", "حفظ طلب الطوارئ", SlaAction.RequestPersistence, 5);
        await Add("SLA-ACK-CRIT", "Critical case acknowledgement", "تأكيد استلام الحالة الحرجة", SlaAction.CriticalAcknowledgement, 60, applies: CasePriority.Critical);
        await Add("SLA-ACK", "Case acknowledgement (non-critical, additional demo target)", "تأكيد استلام الحالة (غير الحرجة)", SlaAction.Acknowledgement, 300, excludes: CasePriority.Critical);
        await Add("SLA-CONTACT", "Initial citizen contact", "التواصل الأولي مع المواطن", SlaAction.InitialCitizenContact, 180);
        await Add("SLA-REFER", "Insurance referral", "الإحالة إلى شركة التأمين", SlaAction.InsuranceReferral, 300);
        await Add("SLA-INS-ACK", "Insurance acknowledgement", "تأكيد شركة التأمين", SlaAction.InsuranceAcknowledgement, 600, insurer: true);
        await Add("SLA-UPD-CRIT", "Critical case update", "تحديث الحالة الحرجة", SlaAction.CriticalCaseUpdate, 1800, applies: CasePriority.Critical, recurring: true);
        await Add("SLA-UPD", "Regular case update", "تحديث الحالة الاعتيادية", SlaAction.RegularCaseUpdate, 3600, excludes: CasePriority.Critical, recurring: true);
        await Add("SLA-EVAC-UPD", "Medical evacuation update", "تحديث الإخلاء الطبي", SlaAction.EvacuationUpdate, 1800, recurring: true, insurer: true);
    }

    private async Task SeedTemplatesAsync()
    {
        var templates = new (string Code, string TitleEn, string TitleAr, string BodyEn, string BodyAr, string Channels, string Severity)[]
        {
            (NotificationTemplates.CoverageActivated, "Travel coverage activated", "تم تفعيل التغطية أثناء السفر",
                "Your demonstration emergency coverage {{certificate}} is active for your trip to {{country}} with {{insurer}}.",
                "تم تفعيل التغطية التجريبية للطوارئ {{certificate}} لرحلتك إلى {{country}} مع {{insurerAr}}.", "Push,Sms", "success"),
            (NotificationTemplates.CoverageEnded, "Travel coverage ending", "انتهاء التغطية أثناء السفر",
                "Welcome back. Coverage {{certificate}} ends on {{endDate}}.", "حمداً لله على السلامة. تنتهي التغطية {{certificate}} في {{endDate}}.", "Push", "info"),
            (NotificationTemplates.EmergencyReceived, "Emergency request received", "تم استلام طلب الطوارئ",
                "Your request {{caseReference}} reached the MA'AKOM operations centre. If your life is in danger call local emergency services now.",
                "وصل طلبك {{caseReference}} إلى مركز عمليات معكم. إذا كانت حياتك في خطر اتصل بالطوارئ المحلية الآن.", "Push,Sms", "warning"),
            (NotificationTemplates.NewEmergencyForOperations, "New emergency request", "طلب طوارئ جديد",
                "{{caseReference}} – {{priority}} – {{country}} – {{patient}}", "{{caseReference}} – {{priority}} – {{country}} – {{patient}}", "", "danger"),
            (NotificationTemplates.CaseAssigned, "Case officer assigned", "تم تعيين مسؤول الحالة",
                "{{officer}} is now handling your case {{caseReference}}.", "يتولى {{officer}} متابعة حالتك {{caseReference}}.", "Push", "info"),
            (NotificationTemplates.CaseAssignedToOfficer, "Case assigned to you", "أسندت إليك حالة",
                "{{caseReference}} ({{priority}}, {{country}}) was assigned to you.", "أسندت إليك الحالة {{caseReference}} ({{priority}}، {{country}}).", "Email", "info"),
            (NotificationTemplates.InsuranceReferral, "New case referral", "إحالة حالة جديدة",
                "Case {{caseReference}} ({{priority}}, {{country}}) requires your action.", "الحالة {{caseReference}} ({{priority}}، {{country}}) بانتظار إجرائكم.", "Email", "warning"),
            (NotificationTemplates.InsuranceResponse, "Partner response received", "تم استلام رد الشريك",
                "Case {{caseReference}}: {{statusEn}}. {{reason}}", "الحالة {{caseReference}}: {{statusAr}}. {{reason}}", "", "info"),
            (NotificationTemplates.HospitalAccepted, "Hospital accepted", "قبول المستشفى",
                "{{hospital}} accepted the patient for case {{caseReference}}.", "وافق {{hospitalAr}} على استقبال المريض للحالة {{caseReference}}.", "Push,Sms", "success"),
            (NotificationTemplates.GopIssued, "Guarantee of payment issued", "تم إصدار خطاب ضمان الدفع",
                "GOP {{gopReference}} was issued to {{hospital}} for case {{caseReference}}.", "تم إصدار خطاب الضمان {{gopReference}} للمستشفى للحالة {{caseReference}}.", "Push", "success"),
            (NotificationTemplates.NewMessage, "New message", "رسالة جديدة",
                "{{sender}} sent a message on case {{caseReference}}.", "أرسل {{sender}} رسالة بخصوص الحالة {{caseReference}}.", "Push", "info"),
            (NotificationTemplates.EvacuationUpdate, "Medical evacuation update", "تحديث الإخلاء الطبي",
                "Case {{caseReference}}: {{update}}", "الحالة {{caseReference}}: {{update}}", "Push,WhatsApp", "info"),
            (NotificationTemplates.SlaBreach, "SLA breached – escalation", "تجاوز مستوى الخدمة – تصعيد",
                "{{policy}} breached on case {{caseReference}} ({{priority}}, {{country}}).", "تم تجاوز {{policyAr}} في الحالة {{caseReference}}.", "Email,Sms", "danger"),
            (NotificationTemplates.SlaWarning, "SLA approaching", "اقتراب موعد مستوى الخدمة",
                "{{policy}} is approaching its target on case {{caseReference}}.", "يقترب {{policyAr}} من الحد المستهدف في الحالة {{caseReference}}.", "", "warning"),
            (NotificationTemplates.CaseResolved, "Case resolved", "تم حل الحالة",
                "Your case {{caseReference}} was resolved. We wish you a speedy recovery.", "تم حل حالتك {{caseReference}}. نتمنى لك الشفاء العاجل.", "Push,Sms", "success"),
            (NotificationTemplates.CaseStatusUpdate, "Case update", "تحديث على الحالة",
                "Case {{caseReference}}: {{statusEn}}.", "الحالة {{caseReference}}: {{statusAr}}.", "Push", "info"),
            (NotificationTemplates.EmbassyCaseInJurisdiction, "Citizen emergency in your jurisdiction", "حالة طارئة لمواطن ضمن نطاقكم",
                "Case {{caseReference}} ({{priority}}) in {{country}} was shared with your mission.", "تمت مشاركة الحالة {{caseReference}} في {{country}} مع البعثة.", "Email", "warning"),
            (NotificationTemplates.ExceptionalRequestSubmitted, "Exceptional coverage request", "طلب تغطية استثنائية",
                "{{reference}} for case {{caseReference}} awaits your review: {{reason}}", "الطلب {{reference}} للحالة {{caseReference}} بانتظار مراجعتكم.", "Email", "warning"),
            (NotificationTemplates.ExceptionalDecision, "Exceptional coverage decision", "قرار التغطية الاستثنائية",
                "{{reference}} ({{caseReference}}) was {{decisionEn}}: {{reason}}", "الطلب {{reference}} ({{caseReference}}): {{decisionAr}}.", "", "info"),
            (NotificationTemplates.CrashDetected, "Possible accident detected", "تم رصد حادث محتمل",
                "Are you OK? Confirm or cancel within {{seconds}} seconds.", "هل أنت بخير؟ أكّد أو ألغِ خلال {{seconds}} ثانية.", "Push", "danger"),
            (NotificationTemplates.DocumentRequested, "Documents requested", "طلب مستندات",
                "Please upload: {{documents}} (case {{caseReference}}).", "يرجى رفع: {{documents}} (الحالة {{caseReference}}).", "Push", "warning"),
            (NotificationTemplates.Escalation, "Case escalated", "تصعيد حالة",
                "Case {{caseReference}} was escalated: {{reason}}", "تم تصعيد الحالة {{caseReference}}: {{reason}}", "Email", "danger"),
            (NotificationTemplates.IntegrationFailure, "Integration failure", "تعذر التكامل",
                "{{detail}} (case {{caseReference}})", "{{detail}} (الحالة {{caseReference}})", "Email", "danger"),
            (NotificationTemplates.MedicalReviewRequested, "Medical review requested", "مطلوب تقييم طبي",
                "Evacuation for case {{caseReference}} ({{country}}) needs a fit-to-fly assessment.", "الإخلاء للحالة {{caseReference}} يحتاج تقييم اللياقة للسفر.", "Email", "warning")
        };
        foreach (var t in templates)
        {
            if (await _templates.AnyAsync(x => x.Code == t.Code)) continue;
            await _templates.InsertAsync(new NotificationTemplate(_guid.Create(), t.Code, t.TitleEn, t.TitleAr, t.BodyEn, t.BodyAr, t.Channels, t.Severity));
        }
    }

    private async Task SeedContentAsync()
    {
        if (await _content.AnyAsync()) return;
        var items = new (ContentType Type, string TitleEn, string TitleAr, string BodyEn, string BodyAr, string Icon)[]
        {
            (ContentType.Awareness, "Before you travel", "قبل السفر",
                "Keep a copy of your passport, register emergency contacts in MA'AKOM, and note the local emergency number of your destination.",
                "احتفظ بنسخة من جواز سفرك، وسجّل جهات الاتصال للطوارئ في معكم، ودوّن رقم الطوارئ المحلي في وجهتك.", "luggage"),
            (ContentType.Awareness, "In a life-threatening emergency", "في الحالات المهددة للحياة",
                "Call local emergency services first. MA'AKOM coordinates assistance and coverage but does not dispatch ambulances.",
                "اتصل بخدمات الطوارئ المحلية أولاً. معكم تنسق المساعدة والتغطية ولا ترسل سيارات الإسعاف.", "emergency"),
            (ContentType.Awareness, "Medicines abroad", "الأدوية في الخارج",
                "Carry prescriptions in English and check the destination's rules for controlled medicines.",
                "احمل الوصفات الطبية باللغة الإنجليزية وتحقق من أنظمة الدولة بشأن الأدوية المقيدة.", "medication"),
            (ContentType.Awareness, "Road safety", "السلامة على الطريق",
                "Use seat belts, respect local driving rules and avoid driving when tired.", "استخدم حزام الأمان واحترم أنظمة القيادة وتجنب القيادة أثناء التعب.", "car"),
            (ContentType.Awareness, "Heat and sun", "الحرارة والشمس",
                "Stay hydrated and avoid strenuous activity at midday in hot destinations.", "اشرب الماء بانتظام وتجنب المجهود الشاق وقت الظهيرة في الأماكن الحارة.", "sun"),
            (ContentType.Awareness, "Water activities", "الأنشطة المائية",
                "Dive and swim only with licensed operators; decompression illness requires specialised care.", "مارس الغوص والسباحة مع جهات مرخصة فقط؛ مرض تخفيف الضغط يتطلب رعاية متخصصة.", "pool"),
            (ContentType.Faq, "Is MA'AKOM an official insurance policy?", "هل معكم وثيقة تأمين رسمية؟",
                "No. This is a demonstration of a proposed national programme. Benefits, limits and insurers shown are illustrative and fictional.",
                "لا. هذا عرض تجريبي لبرنامج وطني مقترح. المزايا والحدود وشركات التأمين المعروضة توضيحية وافتراضية.", "info"),
            (ContentType.Faq, "When is my coverage activated?", "متى تُفعّل التغطية؟",
                "In the proposed model, demonstration coverage activates automatically when a departure from Saudi Arabia is recorded.",
                "في النموذج المقترح تُفعّل التغطية التجريبية تلقائياً عند تسجيل المغادرة من المملكة.", "flight"),
            (ContentType.Faq, "Can I request help if my coverage is inactive?", "هل يمكنني طلب المساعدة إذا كانت التغطية غير نشطة؟",
                "Yes. An emergency request is never blocked by coverage status; eligibility is reviewed separately.",
                "نعم. لا يُمنع طلب الطوارئ بسبب حالة التغطية؛ تتم مراجعة الأهلية بشكل منفصل.", "help"),
            (ContentType.Faq, "What happens if I have no internet?", "ماذا لو لم يكن لدي إنترنت؟",
                "The app saves your request and sends it automatically when the connection returns. It clearly shows when the request has not yet reached the centre.",
                "يحفظ التطبيق طلبك ويرسله تلقائياً عند عودة الاتصال، ويوضح إن لم يصل الطلب بعد إلى المركز.", "wifi_off"),
            (ContentType.Faq, "Who can see my medical documents?", "من يمكنه رؤية مستنداتي الطبية؟",
                "Only authorised operations staff, clinical reviewers and the insurer handling your case. Embassies and family members cannot.",
                "فقط موظفو العمليات المخولون والمراجعون الطبيون وشركة التأمين المسؤولة عن حالتك. لا تطلع عليها السفارات أو أفراد العائلة.", "lock"),
            (ContentType.Faq, "Is my location tracked?", "هل يتم تتبع موقعي؟",
                "No continuous tracking. Your location is shared only with an emergency request, or during an active case if you opt in. You can revoke it anytime.",
                "لا يوجد تتبع مستمر. يُشارك موقعك فقط مع طلب الطوارئ أو أثناء الحالة النشطة إذا وافقت، ويمكنك إلغاء ذلك في أي وقت.", "location"),
            (ContentType.Faq, "Can my family follow my case?", "هل يمكن لعائلتي متابعة حالتي؟",
                "Yes, if you explicitly grant permission to a family member who has a MA'AKOM account.", "نعم، إذا منحت إذناً صريحاً لأحد أفراد العائلة لديه حساب في معكم.", "family"),
            (ContentType.Faq, "Does the app call emergency services for me?", "هل يتصل التطبيق بالطوارئ نيابة عني؟",
                "No. In the demonstration environment calls and messages to real emergency numbers are disabled.", "لا. في البيئة التجريبية تم تعطيل الاتصال الفعلي بأرقام الطوارئ.", "phone")
        };
        var i = 0;
        foreach (var c in items) await _content.InsertAsync(new ContentArticle(_guid.Create(), c.Type, c.TitleEn, c.TitleAr, c.BodyEn, c.BodyAr, ++i) { Icon = c.Icon });
    }

    private async Task SeedRatesAsync()
    {
        if (await _rates.AnyAsync()) return;
        var date = new DateOnly(2026, 11, 30);
        foreach (var (cur, rate) in new[] { ("EUR", 4.05m), ("GBP", 4.75m), ("USD", 3.75m), ("TRY", 0.11m), ("AED", 1.02m), ("EGP", 0.077m), ("THB", 0.105m) })
        {
            await _rates.InsertAsync(new ExchangeRate(_guid.Create(), cur, "SAR", rate, date, "Illustrative rate configured for the demonstration"));
        }
    }
}
