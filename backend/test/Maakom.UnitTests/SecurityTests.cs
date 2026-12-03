using Maakom.Cases;
using Maakom.Common;
using Maakom.Documents;
using Maakom.Integrations;
using Maakom.Integrations.Mock;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Permissions;
using Maakom.Security;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Xunit;

namespace Maakom.UnitTests;

public class SecurityTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc);
    private readonly CaseAccessPolicy _policy = new();

    private static EmergencyCase Case(string country, Guid? citizen, Guid? insurer = null, bool referred = false)
    {
        var c = new EmergencyCase(Guid.NewGuid(), "MAK-1", CaseSource.MobileSos, country, "P", EmergencyCategory.Other, CasePriority.Medium, Now);
        c.SetPatient(citizen, null, "P", citizen is null, false);
        if (referred && insurer.HasValue) c.Refer(insurer.Value, Now);
        return c;
    }

    private static ActorScope Citizen(Guid id, params Guid[] followed) => new()
    {
        UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.Citizen }, CitizenId = id, FollowedCitizenIds = followed
    };

    [Fact]
    public void Citizen_sees_only_own_and_explicitly_followed_cases()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), spouse = Guid.NewGuid();
        _policy.CanView(Case("FR", a), Citizen(a)).ShouldBeTrue();
        _policy.CanView(Case("FR", b), Citizen(a)).ShouldBeFalse();
        _policy.CanView(Case("FR", spouse), Citizen(a, spouse)).ShouldBeTrue();
        _policy.IsCaseOwner(Case("FR", spouse), Citizen(a, spouse)).ShouldBeFalse(); // followers are read-only
        Should.Throw<EntityNotFoundException>(() => _policy.EnsureCanView(Case("FR", b), Citizen(a)));
        _policy.MaxVisibility(Citizen(a)).ShouldBe(CaseVisibility.Citizen);
    }

    [Fact]
    public void Insurer_sees_only_cases_referred_to_it()
    {
        Guid gsi = Guid.NewGuid(), nca = Guid.NewGuid();
        var actor = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.InsuranceOfficer }, OrganizationId = Guid.NewGuid(), InsuranceCompanyId = gsi };
        _policy.CanView(Case("FR", Guid.NewGuid(), gsi, referred: true), actor).ShouldBeTrue();
        _policy.CanView(Case("FR", Guid.NewGuid(), nca, referred: true), actor).ShouldBeFalse();
        _policy.CanView(Case("FR", Guid.NewGuid()), actor).ShouldBeFalse(); // not referred yet
        _policy.MaxVisibility(actor).ShouldBe(CaseVisibility.Partner);
    }

    [Fact]
    public void Embassy_sees_only_its_jurisdiction_or_cases_it_registered()
    {
        var org = Guid.NewGuid();
        var actor = new ActorScope
        {
            UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.EmbassyOfficer }, OrganizationId = org,
            OrganizationType = OrganizationType.Embassy, JurisdictionCountries = ["GB", "IE"]
        };
        _policy.CanView(Case("GB", null), actor).ShouldBeTrue();
        _policy.CanView(Case("FR", null), actor).ShouldBeFalse();
        var own = Case("FR", null);
        own.SetReporter(actor.UserId, org, null, null);
        _policy.CanView(own, actor).ShouldBeTrue();
    }

    [Fact]
    public void Role_without_scope_sees_nothing()
    {
        var actor = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.InsuranceOfficer } }; // no insurer linked
        _policy.CanView(Case("FR", Guid.NewGuid()), actor).ShouldBeFalse();
    }

    [Fact]
    public void Medical_documents_are_restricted()
    {
        Guid owner = Guid.NewGuid(), insurer = Guid.NewGuid(), embassyOrg = Guid.NewGuid();
        var c = Case("GB", owner, insurer, referred: true);
        var medical = new Attachment(Guid.NewGuid(), "r.pdf", "application/pdf", 10, "k", "h", AttachmentCategory.MedicalReport) { CaseId = c.Id, Visibility = CaseVisibility.Citizen };
        medical.IsMedical.ShouldBeTrue();
        var embassy = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.EmbassyOfficer }, OrganizationId = embassyOrg, JurisdictionCountries = ["GB"] };
        var ops = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.OperationsOfficer } };
        var admin = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.SystemAdministrator } };
        var ins = new ActorScope { UserId = Guid.NewGuid(), Roles = new HashSet<string> { MaakomRoles.InsuranceOfficer }, OrganizationId = Guid.NewGuid(), InsuranceCompanyId = insurer };
        _policy.CanDownload(medical, c, Citizen(owner)).ShouldBeTrue();
        _policy.CanDownload(medical, c, ops).ShouldBeTrue();
        _policy.CanDownload(medical, c, ins).ShouldBeTrue();
        _policy.CanDownload(medical, c, embassy).ShouldBeFalse();
        _policy.CanDownload(medical, c, admin).ShouldBeFalse();
        _policy.CanDownload(medical, c, Citizen(Guid.NewGuid(), owner)).ShouldBeFalse(); // family follower
    }

    [Fact]
    public void Internal_attachments_are_invisible_to_citizens()
    {
        Guid owner = Guid.NewGuid();
        var c = Case("FR", owner);
        var internalDoc = new Attachment(Guid.NewGuid(), "n.pdf", "application/pdf", 10, "k", "h", AttachmentCategory.Supporting) { CaseId = c.Id, Visibility = CaseVisibility.Internal };
        _policy.CanDownload(internalDoc, c, Citizen(owner)).ShouldBeFalse();
    }

    [Fact]
    public void Webhook_signature_is_verified_with_replay_window()
    {
        var key = Guid.NewGuid().ToString("N"); // random per test run
        var body = "{\"eventId\":\"E1\"}";
        var sentAt = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var header = WebhookSignature.Create(key, body, sentAt);
        WebhookSignature.Verify(key, body, header, sentAt.AddSeconds(10), TimeSpan.FromMinutes(5), out _).ShouldBeTrue();
        WebhookSignature.Verify(key, body + " ", header, sentAt.AddSeconds(10), TimeSpan.FromMinutes(5), out var f1).ShouldBeFalse();
        f1.ShouldBe("signature mismatch");
        WebhookSignature.Verify(Guid.NewGuid().ToString("N"), body, header, sentAt.AddSeconds(10), TimeSpan.FromMinutes(5), out _).ShouldBeFalse();
        WebhookSignature.Verify(key, body, header, sentAt.AddSeconds(1000), TimeSpan.FromMinutes(5), out var f2).ShouldBeFalse();
        f2!.ShouldContain("tolerance");
        WebhookSignature.Verify(key, body, null, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5), out _).ShouldBeFalse();
        WebhookSignature.Verify(key, body, "garbage", DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5), out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("application/pdf", new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, true)]
    [InlineData("application/pdf", new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00 }, false)] // Windows executable renamed to .pdf
    [InlineData("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, true)]
    [InlineData("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, true)]
    [InlineData("image/jpeg", new byte[] { 0x3C, 0x73, 0x76, 0x67 }, false)] // SVG/HTML pretending to be JPEG
    [InlineData("audio/webm", new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }, true)]
    [InlineData("text/html", new byte[] { 0x3C, 0x68 }, false)]
    public void Upload_content_must_match_declared_type(string contentType, byte[] head, bool expected) =>
        DocumentAppService.MatchesSignature(contentType, head).ShouldBe(expected);

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("..\\..\\windows\\win.ini", "win.ini")]
    [InlineData("report<script>.pdf", "reportscript.pdf")]
    [InlineData("   ", "upload")]
    public void File_names_are_sanitised(string input, string expected) => DocumentAppService.SanitizeFileName(input).ShouldBe(expected);

    [Fact]
    public void Personal_identifiers_are_masked()
    {
        Masking.MaskNationalId("1000000042").ShouldBe("1•••••0042");
        Masking.MaskPhone("+966500000123").ShouldEndWith("123");
        Masking.MaskPhone("+966500000123").ShouldNotContain("50000");
        Masking.MaskEmail("citizen@demo.maakom.invalid").ShouldBe("c•••@demo.maakom.invalid");
    }

    [Fact]
    public void Notification_templates_render_placeholders() =>
        NotificationManager.Render("Case {{caseReference}} – {{status}}", new Dictionary<string, string?> { ["caseReference"] = "MAK-1", ["status"] = "Resolved" })
            .ShouldBe("Case MAK-1 – Resolved");

    [Fact]
    public void Permission_matrix_enforces_least_privilege()
    {
        var m = MaakomPermissionMatrix.RolePermissions;
        m.Keys.ShouldBe(MaakomRoles.All, ignoreOrder: true);
        m[MaakomRoles.EmbassyOfficer].ShouldNotContain(MaakomPermissions.Insurance.GopIssue);
        m[MaakomRoles.EmbassyOfficer].ShouldNotContain(MaakomPermissions.Exceptional.Review);
        m[MaakomRoles.OperationsOfficer].ShouldNotContain(MaakomPermissions.Insurance.GopIssue);
        m[MaakomRoles.OperationsOfficer].ShouldNotContain(MaakomPermissions.Exceptional.Review);
        m[MaakomRoles.InternationalAssistanceOfficer].ShouldNotContain(MaakomPermissions.Insurance.GopIssue);
        m[MaakomRoles.Citizen].ShouldNotContain(MaakomPermissions.Cases.ViewInternal);
        m[MaakomRoles.Auditor].ShouldNotContain(MaakomPermissions.Cases.Update);
        m[MaakomRoles.SystemAdministrator].ShouldNotContain(MaakomPermissions.Evacuation.MedicalClearance);
        m.Where(kv => kv.Value.Contains(MaakomPermissions.Evacuation.MedicalClearance)).Select(kv => kv.Key).ShouldBe([MaakomRoles.MedicalReviewer]);
        m.Where(kv => kv.Value.Contains(MaakomPermissions.Exceptional.Review)).Select(kv => kv.Key).ShouldBe([MaakomRoles.ExceptionalCoverageApprover]);
        // Child permissions are always granted together with their parent.
        foreach (var (role, perms) in m)
        {
            foreach (var p in perms.Where(p => p.Count(ch => ch == '.') >= 2))
            {
                var parent = p[..p.LastIndexOf('.')];
                if (parent is "Maakom.Treatment" or "Maakom.Messaging" or "Maakom.Documents" or "Maakom.Dashboards" or "Maakom.Insurance.Gop") continue;
                perms.ShouldContain(parent, $"{role}: {p} requires {parent}");
            }
        }
    }

    [Fact]
    public void Crash_detection_capability_is_reported_honestly_and_only_simulated_signals_are_accepted()
    {
        var provider = new SimulatedCrashDetectionProvider();
        provider.GetCapability("iOS").RequiresEntitlement.ShouldBeTrue();
        provider.GetCapability("iOS").Supported.ShouldBeFalse();
        provider.GetCapability("Android").Supported.ShouldBeFalse();
        provider.GetCapability("Web").Supported.ShouldBeFalse();
        provider.IsAcceptable(new CrashSignal("d", Now, 1, 1, "Accelerometer", 0.5), out _).ShouldBeFalse();
        provider.IsAcceptable(new CrashSignal("d", Now, 1, 1, "Simulator", 0.9), out _).ShouldBeTrue();
        provider.IsAcceptable(new CrashSignal("d", Now, 99, 1, "Simulator", 0.9), out _).ShouldBeFalse();
    }
}
