using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Sla;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Xunit;

namespace Maakom.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthenticationAndIsolationTests
{
    private readonly MaakomApiFactory _f;
    public AuthenticationAndIsolationTests(MaakomApiFactory f) => _f = f;

    [Fact]
    public async Task Anonymous_and_invalid_tokens_are_rejected_with_401()
    {
        using var anon = _f.CreateClient();
        (await anon.GetAsync("/api/app/case")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anon.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        (await anon.GetAsync("/api/app/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_roles_organisation_and_workspace()
    {
        var ops = await _f.ClientAsync("ops.officer");
        var me = await ops.GetJsonAsync("/api/app/me");
        me.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldContain("OperationsOfficer");
        me.Str("primaryWorkspace").ShouldBe("operations");
        me.Str("organizationNameEn").ShouldContain("Operations Centre");
        var embassy = await (await _f.ClientAsync("embassy.london")).GetJsonAsync("/api/app/me");
        embassy.GetProperty("jurisdictionCountries").EnumerateArray().Select(c => c.GetString()).ShouldBe(["GB", "IE"], ignoreOrder: true);
    }

    [Fact]
    public async Task Citizen_cannot_access_another_citizens_case_by_changing_the_identifier()
    {
        var uk = await _f.ClientAsync("citizen.uk");
        var ukCase = (await uk.GetJsonAsync("/api/app/citizen/my-cases")).GetProperty("items")[0].Str("id");
        var fr = await _f.ClientAsync("citizen.france");
        (await fr.GetAsync($"/api/app/case/{ukCase}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await fr.GetAsync($"/api/app/case/{ukCase}/timeline")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await fr.GetAsync($"/api/app/messaging/{ukCase}/messages")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await fr.PostAsJsonAsync($"/api/app/messaging/{ukCase}/send", new { body = "hi", conversationType = "CitizenOperations" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var list = await fr.GetJsonAsync("/api/app/case?MaxResultCount=500");
        list.GetProperty("items").EnumerateArray().ShouldNotContain(i => i.Str("id") == ukCase);
    }

    [Fact]
    public async Task Insurer_cannot_access_another_insurers_cases()
    {
        var nca = await _f.ClientAsync("insurer.nca");
        var ncaItems = (await nca.GetJsonAsync("/api/app/case?MaxResultCount=500")).GetProperty("items").EnumerateArray().ToList();
        ncaItems.ShouldNotBeEmpty();
        ncaItems.Select(i => i.Str("insuranceCompanyId")).Distinct().Count().ShouldBe(1);
        var gsi = await _f.ClientAsync("insurer.gsi");
        (await gsi.GetAsync($"/api/app/case/{ncaItems[0].Str("id")}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var gsiItems = (await gsi.GetJsonAsync("/api/app/case?MaxResultCount=500")).GetProperty("items").EnumerateArray();
        gsiItems.ShouldNotContain(i => i.Str("insuranceCompanyId") == ncaItems[0].Str("insuranceCompanyId"));
    }

    [Fact]
    public async Task Embassy_is_limited_to_its_jurisdiction()
    {
        var paris = await _f.ClientAsync("embassy.paris");
        var items = (await paris.GetJsonAsync("/api/app/case?MaxResultCount=500")).GetProperty("items").EnumerateArray().ToList();
        items.ShouldAllBe(i => i.Str("countryCode") == "FR" || i.Str("countryCode") == "MC");
        var ops = await _f.ClientAsync("ops.officer");
        var gbCase = (await ops.GetJsonAsync("/api/app/case?CountryCode=GB&MaxResultCount=1")).GetProperty("items")[0].Str("id");
        (await paris.GetAsync($"/api/app/case/{gbCase}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var create = await paris.PostAsJsonAsync("/api/app/case", new { description = "outside", countryCode = "GB", isUnidentified = true }, HttpExtensions.Json);
        create.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Only_insurers_issue_gops_and_only_approvers_decide_exceptional_coverage()
    {
        var ops = await _f.ClientAsync("ops.officer");
        var gops = (await ops.GetJsonAsync("/api/app/partner-case/gops?MaxResultCount=200")).GetProperty("items").EnumerateArray()
            .Where(g => g.Str("status") is "Requested" or "UnderReview").ToList();
        gops.ShouldNotBeEmpty();
        var gopId = gops[0].Str("id");
        (await ops.PostAsJsonAsync($"/api/app/partner-case/{gopId}/issue-gop", new { approvedAmount = 10, currency = "EUR", validityDays = 30 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var embassy = await _f.ClientAsync("embassy.london");
        (await embassy.PostAsJsonAsync($"/api/app/partner-case/{gopId}/issue-gop", new { approvedAmount = 10, currency = "EUR", validityDays = 30 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var approver = await _f.ClientAsync("exceptional.approver");
        var pending = (await approver.GetJsonAsync("/api/app/exceptional-coverage?MaxResultCount=50")).GetProperty("items").EnumerateArray()
            .First(x => x.Str("status") is "Submitted" or "UnderReview");
        var supervisor = await _f.ClientAsync("ops.supervisor");
        (await supervisor.PostAsJsonAsync($"/api/app/exceptional-coverage/{pending.Str("id")}/decide", new { approve = true, decisionReason = "self-approval" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Medical_documents_are_protected()
    {
        var uk = await _f.ClientAsync("citizen.uk");
        var caseId = (await uk.GetJsonAsync("/api/app/citizen/my-cases")).GetProperty("items")[0].Str("id");
        var ops = await _f.ClientAsync("ops.officer");
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent("%PDF-1.4\n% synthetic report\n"u8.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "File", "report.pdf");
        form.Add(new StringContent("MedicalReport"), "Category");
        form.Add(new StringContent("Citizen"), "Visibility");
        var att = await (await ops.PostAsync($"/api/app/document/{caseId}/upload", form)).JsonAsync();
        att.GetProperty("isMedical").GetBoolean().ShouldBeTrue();
        var url = $"/api/app/document/{att.Str("id")}/download";

        (await uk.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);                                            // the patient
        (await (await _f.ClientAsync("embassy.london")).GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden); // embassy (jurisdiction GB)
        (await (await _f.ClientAsync("citizen.france")).GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound); // another citizen
        (await (await _f.ClientAsync("sysadmin")).GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);      // least privilege
        (await (await _f.ClientAsync("insurer.gsi")).GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);    // other insurer

        using var spoof = new MultipartFormDataContent();
        var bad = new ByteArrayContent([0x4D, 0x5A, 0x90, 0x00, 0x03]);
        bad.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        spoof.Add(bad, "File", "invoice.pdf");
        (await ops.PostAsync($"/api/app/document/{caseId}/upload", spoof)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}

[Collection(ApiCollection.Name)]
public class EmergencyWorkflowTests
{
    private readonly MaakomApiFactory _f;
    public EmergencyWorkflowTests(MaakomApiFactory f) => _f = f;

    private static object Sos(string id, string category = "Accident", bool lifeThreatening = false) => new
    {
        clientRequestId = id, category, description = "integration test", latitude = 48.85, longitude = 2.35, countryCode = "FR", isLifeThreatening = lifeThreatening
    };

    [Fact]
    public async Task Sos_is_persisted_with_reference_timeline_and_sla_and_is_idempotent_under_concurrency()
    {
        var citizen = await _f.ClientAsync("citizen.france");
        var id = Guid.NewGuid().ToString();
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => citizen.PostJsonAsync("/api/app/case/sos", Sos(id))));
        results.Select(r => r.Str("caseId")).Distinct().Count().ShouldBe(1);
        results.Count(r => !r.GetProperty("wasDuplicateSubmission").GetBoolean()).ShouldBe(1);
        var caseId = results[0].Str("caseId");
        results[0].Str("referenceNumber").ShouldStartWith("MAK-");
        results[0].Str("guidanceEn").ShouldContain("does not dispatch ambulances");

        var ops = await _f.ClientAsync("ops.officer");
        var detail = await ops.GetJsonAsync($"/api/app/case/{caseId}");
        detail.Str("status").ShouldBe("New");
        detail.Str("countryCode").ShouldBe("FR");
        detail.GetProperty("sla").EnumerateArray().Select(s => s.Str("policyCode")).ShouldContain("SLA-PERSIST");
        detail.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()).ShouldContain("acknowledge");
        var timeline = await citizen.GetJsonAsync($"/api/app/case/{caseId}/timeline");
        timeline.EnumerateArray().Select(t => t.Str("eventType")).ShouldContain("RequestReceived");
        var notifications = await ops.GetJsonAsync("/api/app/notification");
        notifications.GetProperty("items").EnumerateArray().ShouldContain(n => n.Str("caseId") == caseId);
    }

    [Fact]
    public async Task Critical_cases_notify_the_embassy_with_jurisdiction()
    {
        var citizen = await _f.ClientAsync("citizen.uk");
        var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", new { clientRequestId = Guid.NewGuid().ToString(), category = "Cardiac", isLifeThreatening = true, countryCode = "GB" })).Str("caseId");
        var embassy = await _f.ClientAsync("embassy.london");
        var notes = await embassy.GetJsonAsync("/api/app/notification?maxResultCount=50");
        notes.GetProperty("items").EnumerateArray().ShouldContain(n => n.Str("caseId") == caseId && n.Str("templateCode") == "EmbassyCaseInJurisdiction");
        var paris = await _f.ClientAsync("embassy.paris");
        (await paris.GetJsonAsync("/api/app/notification?maxResultCount=50")).GetProperty("items").EnumerateArray().ShouldNotContain(n => n.Str("caseId") == caseId);
    }

    [Fact]
    public async Task Sos_is_accepted_even_without_active_coverage()
    {
        var citizen = await _f.ClientAsync("citizen.turkiye");
        var r = await citizen.PostJsonAsync("/api/app/case/sos", Sos(Guid.NewGuid().ToString()));
        var ops = await _f.ClientAsync("ops.officer");
        var caseId = r.Str("caseId");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/acknowledge");
        var d = await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/verify-coverage");
        d.Str("coverageStatus").ShouldBe("Ineligible");
        d.Str("status").ShouldBe("Acknowledged"); // emergency handling continues independently of coverage
    }

    [Fact]
    public async Task Invalid_transitions_are_rejected_with_409_and_reopen_needs_supervisor()
    {
        var citizen = await _f.ClientAsync("citizen.france");
        var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", Sos(Guid.NewGuid().ToString()))).Str("caseId");
        var ops = await _f.ClientAsync("ops.officer");
        var resolve = await ops.PostAsJsonAsync($"/api/app/case-operations/{caseId}/resolve", new { summary = "too early" });
        resolve.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await resolve.Content.ReadAsStringAsync()).ShouldContain("Maakom:InvalidTransition");

        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/acknowledge");
        var me = (await ops.GetJsonAsync("/api/app/case/officers")).EnumerateArray().First(o => o.Str("userName") == "ops.officer");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/assign", new { officerUserId = me.Str("userId") });
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/record-citizen-contact", new { channel = "Phone", summary = "Called", shareWithCitizen = true });
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/resolve", new { summary = "done" });
        (await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/close", new { reason = "done" })).Str("status").ShouldBe("Closed");
        (await ops.PostAsJsonAsync($"/api/app/case-operations/{caseId}/reopen", new { reason = "new symptoms" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var supervisor = await _f.ClientAsync("ops.supervisor");
        (await supervisor.PostAsJsonAsync($"/api/app/case-operations/{caseId}/reopen", new { reason = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await supervisor.PostJsonAsync($"/api/app/case-operations/{caseId}/reopen", new { reason = "Citizen reported new symptoms" })).Str("status").ShouldBe("InProgress");
        var transitions = await supervisor.GetJsonAsync($"/api/app/case/{caseId}/transitions");
        transitions.EnumerateArray().ShouldContain(t => t.Str("toState") == "InProgress" && t.Str("reason") == "Citizen reported new symptoms" && t.Str("actorName") != "");
    }

    [Fact]
    public async Task Citizen_may_cancel_an_accidental_request_but_not_once_work_started()
    {
        var citizen = await _f.ClientAsync("citizen.france");
        var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", Sos(Guid.NewGuid().ToString()))).Str("caseId");
        (await citizen.PostJsonAsync($"/api/app/case-operations/{caseId}/cancel", new { reason = "Pressed by mistake" })).Str("status").ShouldBe("Cancelled");

        var second = (await citizen.PostJsonAsync("/api/app/case/sos", Sos(Guid.NewGuid().ToString()))).Str("caseId");
        var ops = await _f.ClientAsync("ops.officer");
        var me = (await ops.GetJsonAsync("/api/app/case/officers")).EnumerateArray().First(o => o.Str("userName") == "ops.officer");
        await ops.PostJsonAsync($"/api/app/case-operations/{second}/assign", new { officerUserId = me.Str("userId") });
        (await citizen.PostAsJsonAsync($"/api/app/case-operations/{second}/cancel", new { reason = "No longer needed" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Internal_notes_and_timeline_never_reach_the_citizen()
    {
        var citizen = await _f.ClientAsync("citizen.france");
        var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", Sos(Guid.NewGuid().ToString()))).Str("caseId");
        var ops = await _f.ClientAsync("ops.officer");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/note", new { text = "INTERNAL: possible fraud check", visibility = "Internal" });
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/note", new { text = "We are arranging a hospital", visibility = "Citizen" });
        var notes = await citizen.GetJsonAsync($"/api/app/case/{caseId}/notes");
        notes.EnumerateArray().Select(n => n.Str("text")).ShouldBe(["We are arranging a hospital"]);
        (await citizen.GetJsonAsync($"/api/app/case/{caseId}/timeline")).EnumerateArray().ShouldAllBe(t => t.Str("visibility") == "Citizen");
        (await citizen.GetAsync($"/api/app/case/{caseId}/transitions")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var detail = await citizen.GetJsonAsync($"/api/app/case/{caseId}");
        detail.GetProperty("sla").GetArrayLength().ShouldBe(0);
        detail.Str("viewLevel").ShouldBe("Citizen");
    }
}

[Collection(ApiCollection.Name)]
public class IntegrationReliabilityTests
{
    private readonly MaakomApiFactory _f;
    public IntegrationReliabilityTests(MaakomApiFactory f) => _f = f;

    private async Task<string> ReferredCaseAsync()
    {
        var citizen = await _f.ClientAsync("citizen.france");
        var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", new { clientRequestId = Guid.NewGuid().ToString(), category = "Trauma", countryCode = "FR" })).Str("caseId");
        var ops = await _f.ClientAsync("ops.officer");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/acknowledge");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/verify-coverage");
        await ops.PostJsonAsync($"/api/app/case-operations/{caseId}/refer-to-insurer", new { });
        return caseId;
    }

    private async Task<int> DispatchAsync()
    {
        using var scope = _f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().ProcessBatchAsync(100);
    }

    private async Task<List<OutboxMessage>> OutboxForAsync(Guid caseId)
    {
        using var scope = _f.Services.CreateScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        using var _ = uow.Begin();
        return await scope.ServiceProvider.GetRequiredService<IRepository<OutboxMessage, Guid>>().GetListAsync(m => m.CaseId == caseId);
    }

    [Fact]
    public async Task Outbox_delivers_referral_exactly_once_with_idempotency_key_and_records_external_reference()
    {
        _f.Fakes.NextOutcome = IntegrationOutcome.Success;
        var caseId = await ReferredCaseAsync();
        var outbox = (await OutboxForAsync(Guid.Parse(caseId))).Single(m => m.EventType == OutboxEventTypes.InsuranceReferral);
        await DispatchAsync();
        await DispatchAsync();
        _f.Fakes.Calls.Count(c => c.Operation == "referral" && c.IdempotencyKey == outbox.Id.ToString()).ShouldBe(1);
        (await OutboxForAsync(Guid.Parse(caseId))).Single(m => m.Id == outbox.Id).ProcessedAt.ShouldNotBeNull();
        var detail = await (await _f.ClientAsync("ops.officer")).GetJsonAsync($"/api/app/case/{caseId}");
        detail.Str("externalInsurerReference").ShouldStartWith("EXT-referral-");
    }

    [Fact]
    public async Task Temporary_failures_are_retried_and_permanent_failures_dead_lettered_and_escalated()
    {
        _f.Fakes.NextOutcome = IntegrationOutcome.TemporaryFailure;
        var caseId = await ReferredCaseAsync();
        await DispatchAsync();
        var msg = (await OutboxForAsync(Guid.Parse(caseId))).Single(m => m.EventType == OutboxEventTypes.InsuranceReferral);
        msg.ProcessedAt.ShouldBeNull();
        msg.DeadLettered.ShouldBeFalse();
        msg.Attempts.ShouldBe(1);
        msg.NextAttemptAt.ShouldBeGreaterThan(DateTime.UtcNow);

        _f.Fakes.NextOutcome = IntegrationOutcome.PermanentFailure;
        var second = await ReferredCaseAsync();
        await DispatchAsync();
        var dead = (await OutboxForAsync(Guid.Parse(second))).Single(m => m.EventType == OutboxEventTypes.InsuranceReferral);
        dead.DeadLettered.ShouldBeTrue();
        var timeline = await (await _f.ClientAsync("ops.officer")).GetJsonAsync($"/api/app/case/{second}/timeline");
        timeline.EnumerateArray().ShouldContain(t => t.Str("eventType") == "IntegrationFailure");
        _f.Fakes.NextOutcome = IntegrationOutcome.Success;
    }

    [Fact]
    public async Task Webhooks_require_a_valid_signature_and_duplicates_have_no_effect()
    {
        var sim = await _f.ClientAsync("sysadmin");
        var citizen = (await sim.GetJsonAsync("/api/app/simulator/citizens")).EnumerateArray().First(c => c.Str("userName") == "citizen.family");
        var payload = new BorderCrossingNotification($"IT-{Guid.NewGuid():N}", "1000000003", "Departure", DateTime.UtcNow, "DE", "RUH", "SV100");
        (await _f.PostSignedAsync("/api/integrations/webhooks/border-control", payload, key: "wrong-key")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _f.PostSignedAsync("/api/integrations/webhooks/border-control", payload)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var dup = await (await _f.PostSignedAsync("/api/integrations/webhooks/border-control", payload)).JsonAsync();
        dup.GetProperty("duplicate").GetBoolean().ShouldBeTrue();
        var events = await sim.GetJsonAsync($"/api/app/simulator/border-events?citizenId={citizen.Str("id")}");
        events.EnumerateArray().Count(e => e.Str("externalEventId") == payload.EventId).ShouldBe(1);
        var card = await (await _f.ClientAsync("citizen.family")).GetJsonAsync("/api/app/citizen/insurance-card");
        card.Str("status").ShouldBe("Active");
        card.Str("destinationCountryCode").ShouldBe("DE");
    }

    [Fact]
    public async Task Return_to_kingdom_ends_coverage_but_keeps_active_cases_open_and_delayed_events_do_not_reactivate()
    {
        var sim = await _f.ClientAsync("sysadmin");
        var thai = await _f.ClientAsync("citizen.thailand");
        var caseId = (await thai.PostJsonAsync("/api/app/case/sos", new { clientRequestId = Guid.NewGuid().ToString(), category = "AcuteIllness", countryCode = "TH" })).Str("caseId");
        var citizenId = (await sim.GetJsonAsync("/api/app/simulator/citizens")).EnumerateArray().First(c => c.Str("userName") == "citizen.thailand").Str("id");
        var arrival = await sim.PostJsonAsync("/api/app/simulator/trigger-border-event", new { citizenId, direction = "Arrival", countryCode = "TH" });
        arrival[0].Str("status").ShouldBe("Processed");
        var detail = await (await _f.ClientAsync("ops.officer")).GetJsonAsync($"/api/app/case/{caseId}");
        detail.Str("status").ShouldBe("New");
        (await (await _f.ClientAsync("ops.officer")).GetJsonAsync($"/api/app/case/{caseId}/timeline")).EnumerateArray()
            .ShouldContain(t => t.Str("eventType") == "CitizenReturnedToKingdom");
        // A delayed departure (older than the processed arrival) is recorded as out of order and does not re-activate coverage.
        var late = await sim.PostJsonAsync("/api/app/simulator/trigger-border-event", new { citizenId, direction = "Departure", countryCode = "TH", occurredAt = DateTime.UtcNow.AddDays(-30) });
        late[0].Str("status").ShouldBe("OutOfOrder");
        (await thai.GetJsonAsync("/api/app/citizen/insurance-card")).Str("status").ShouldNotBe("PendingVerification");
    }
}

[Collection(ApiCollection.Name)]
public class SlaAndRealtimeTests
{
    private readonly MaakomApiFactory _f;
    public SlaAndRealtimeTests(MaakomApiFactory f) => _f = f;

    [Fact]
    public async Task Unacknowledged_critical_case_breaches_sla_escalates_and_notifies_supervisors()
    {
        var sim = await _f.ClientAsync("sysadmin");
        await sim.PostJsonAsync("/api/app/simulator/set-sla-acceleration?factor=60");
        try
        {
            var citizen = await _f.ClientAsync("citizen.uk");
            var caseId = (await citizen.PostJsonAsync("/api/app/case/sos", new { clientRequestId = Guid.NewGuid().ToString(), category = "Cardiac", isLifeThreatening = true, countryCode = "GB" })).Str("caseId");
            await Task.Delay(1500); // 60 s target / factor 60 = 1 s
            await sim.PostJsonAsync("/api/app/simulator/evaluate-sla-now");
            var supervisor = await _f.ClientAsync("ops.supervisor");
            var detail = await supervisor.GetJsonAsync($"/api/app/case/{caseId}");
            detail.GetProperty("sla").EnumerateArray().ShouldContain(s => s.Str("policyCode") == "SLA-ACK-CRIT" && s.Str("status") == "Breached");
            detail.GetProperty("escalations").GetArrayLength().ShouldBeGreaterThan(0);
            var notes = await supervisor.GetJsonAsync("/api/app/notification?maxResultCount=50");
            notes.GetProperty("items").EnumerateArray().ShouldContain(n => n.Str("templateCode") == "SlaBreach" && n.Str("caseId") == caseId);
        }
        finally
        {
            await sim.PostJsonAsync("/api/app/simulator/set-sla-acceleration?factor=1");
        }
    }

    private HubConnection Hub(string bearer) => new HubConnectionBuilder()
        .WithUrl(new Uri(_f.Server.BaseAddress, "/signalr-hubs/case"), o =>
        {
            o.HttpMessageHandlerFactory = _ => _f.Server.CreateHandler();
            o.Transports = HttpTransportType.LongPolling;
            o.AccessTokenProvider = () => Task.FromResult<string?>(bearer);
        })
        .Build();

    [Fact]
    public async Task Operations_receive_new_sos_in_real_time_and_other_citizens_do_not()
    {
        await using var ops = Hub(await _f.TokenAsync("ops.officer"));
        await using var otherCitizen = Hub(await _f.TokenAsync("citizen.uk"));
        var opsReceived = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var leaked = false;
        ops.On<JsonElement>("caseChanged", e => { if (e.GetProperty("isNew").GetBoolean()) opsReceived.TrySetResult(e); });
        otherCitizen.On<JsonElement>("caseChanged", _ => leaked = true);
        await ops.StartAsync();
        await otherCitizen.StartAsync();

        var citizen = await _f.ClientAsync("citizen.france");
        var sos = await citizen.PostJsonAsync("/api/app/case/sos", new { clientRequestId = Guid.NewGuid().ToString(), category = "Trauma", countryCode = "FR" });
        var evt = await opsReceived.Task.WaitAsync(TimeSpan.FromSeconds(20));
        evt.Str("caseId").ShouldBe(sos.Str("caseId"));
        await Task.Delay(1000);
        leaked.ShouldBeFalse();
    }
}

[Collection(ApiCollection.Name)]
public class BrandingTests
{
    private readonly MaakomApiFactory _f;
    public BrandingTests(MaakomApiFactory f) => _f = f;

    [Fact]
    public async Task Branding_is_public_and_server_pages_render_the_configured_brand()
    {
        using var anon = _f.CreateClient();
        var b = await anon.GetJsonAsync("/api/app/branding");
        b.Str("brand").ShouldBe("maakum");
        b.Str("nameEn").ShouldBe("MA'AKUM");
        b.GetProperty("available").EnumerateArray().Select(x => x.GetString()).ShouldBe(new[] { "maakum", "classic" });

        var landing = await anon.GetStringAsync("/");
        landing.ShouldContain("data-brand=\"maakum\"");
        landing.ShouldContain("data-testid=\"brand-logo\"");
        landing.ShouldContain("/branding/maakum/favicon.svg");
        (await anon.GetAsync("/branding/maakum/favicon.svg")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await anon.GetAsync("/branding/classic/favicon.svg")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}

