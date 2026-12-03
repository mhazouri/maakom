using System.Diagnostics;
using System.Text.Json;
using Maakom.Cases;
using Maakom.Common;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Security;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.Integration;

/// <summary>
/// Dispatches transactional-outbox messages to provider adapters. Each message is handled in its own unit of work;
/// transient failures are retried with exponential backoff, permanent failures are dead-lettered and escalated to operations.
/// The outbox message id is the idempotency key sent to the external system, and successful handling is recorded in the
/// inbox so a crash between "external call succeeded" and "marked processed" never repeats the business effect.
/// </summary>
public class OutboxDispatcher : ITransientDependency
{
    public static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10)
    ];

    private readonly IRepository<OutboxMessage, Guid> _outbox;
    private readonly IRepository<InboxMessage, Guid> _inbox;
    private readonly IRepository<IntegrationEvent, Guid> _log;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IInsuranceCaseProvider _insurer;
    private readonly IInternationalAssistanceProvider _assistance;
    private readonly IHospitalDirectoryProvider _hospitals;
    private readonly IGuaranteeOfPaymentProvider _gopProvider;
    private readonly IMedicalEvacuationProvider _evacuation;
    private readonly PartnerCaseAppService _partner;
    private readonly CaseWorkflowManager _workflow;
    private readonly NotificationManager _notifications;
    private readonly IUnitOfWorkManager _uow;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly ILogger<OutboxDispatcher> _logger;
    private readonly IExternalReferenceWriter _references;

    public OutboxDispatcher(
        IRepository<OutboxMessage, Guid> outbox,
        IRepository<InboxMessage, Guid> inbox,
        IRepository<IntegrationEvent, Guid> log,
        IRepository<EmergencyCase, Guid> cases,
        IRepository<GuaranteeOfPayment, Guid> gops,
        IRepository<HospitalAdmission, Guid> admissions,
        IInsuranceCaseProvider insurer,
        IInternationalAssistanceProvider assistance,
        IHospitalDirectoryProvider hospitals,
        IGuaranteeOfPaymentProvider gopProvider,
        IMedicalEvacuationProvider evacuation,
        PartnerCaseAppService partner,
        CaseWorkflowManager workflow,
        NotificationManager notifications,
        IUnitOfWorkManager uow,
        IGuidGenerator guid,
        IClock clock,
        ILogger<OutboxDispatcher> logger,
        IExternalReferenceWriter references)
    {
        _references = references;
        _outbox = outbox;
        _inbox = inbox;
        _log = log;
        _cases = cases;
        _gops = gops;
        _admissions = admissions;
        _insurer = insurer;
        _assistance = assistance;
        _hospitals = hospitals;
        _gopProvider = gopProvider;
        _evacuation = evacuation;
        _partner = partner;
        _workflow = workflow;
        _notifications = notifications;
        _uow = uow;
        _guid = guid;
        _clock = clock;
        _logger = logger;
    }

    public async Task<int> ProcessBatchAsync(int batchSize = 20, CancellationToken ct = default)
    {
        List<Guid> ids;
        using (var uow = _uow.Begin(requiresNew: true))
        {
            var now = _clock.Now;
            ids = (await _outbox.GetListAsync(m => m.ProcessedAt == null && !m.DeadLettered && m.NextAttemptAt <= now, cancellationToken: ct))
                .OrderBy(m => m.OccurredAt).Take(batchSize).Select(m => m.Id).ToList();
            await uow.CompleteAsync(ct);
        }

        foreach (var id in ids)
        {
            try
            {
                await ProcessOneAsync(id, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox message {OutboxId} failed unexpectedly", id);
                await MarkFailureAsync(id, IntegrationOutcome.TemporaryFailure, ex.Message);
            }
        }
        return ids.Count;
    }

    private async Task ProcessOneAsync(Guid id, CancellationToken ct)
    {
        using var uow = _uow.Begin(requiresNew: true, isTransactional: true);
        var msg = await _outbox.GetAsync(id, cancellationToken: ct);
        if (msg.ProcessedAt.HasValue) return;

        // Exactly-once business effect: if a previous attempt already completed the handler, just mark processed.
        if (await _inbox.AnyAsync(i => i.Source == InboxSources.OutboxHandler && i.MessageId == msg.Id.ToString(), ct))
        {
            msg.ProcessedAt = _clock.Now;
            await _outbox.UpdateAsync(msg, cancellationToken: ct);
            await uow.CompleteAsync(ct);
            return;
        }

        msg.Attempts++;
        var context = new IntegrationContext(msg.Id.ToString(), msg.CorrelationId ?? msg.Id.ToString());
        var sw = Stopwatch.StartNew();
        var (provider, result, summary, caseRef) = await DispatchAsync(msg, context, ct);
        sw.Stop();

        var evt = new IntegrationEvent(_guid.Create(), provider, IntegrationDirection.Outbound, msg.EventType, _clock.Now)
        {
            IdempotencyKey = context.IdempotencyKey,
            ExternalReference = result.ExternalReference,
            CaseId = msg.CaseId,
            CaseReference = caseRef,
            Attempts = msg.Attempts,
            HttpStatus = result.HttpStatus,
            ElapsedMilliseconds = result.ElapsedMilliseconds > 0 ? result.ElapsedMilliseconds : sw.ElapsedMilliseconds,
            PayloadSummary = summary,
            Error = result.Error,
            CorrelationId = msg.CorrelationId
        };

        switch (result.Outcome)
        {
            case IntegrationOutcome.Success:
            case IntegrationOutcome.Rejected:
                evt.Status = result.Outcome == IntegrationOutcome.Success ? IntegrationEventStatus.Succeeded : IntegrationEventStatus.Rejected;
                evt.CompletedAt = _clock.Now;
                await ApplyResultAsync(msg, result, ct);
                msg.ProcessedAt = _clock.Now;
                msg.LastError = result.Error;
                await _inbox.InsertAsync(new InboxMessage(_guid.Create(), InboxSources.OutboxHandler, msg.Id.ToString(), msg.EventType, _clock.Now) { ProcessedAt = _clock.Now }, cancellationToken: ct);
                break;
            case IntegrationOutcome.TemporaryFailure when msg.Attempts < Backoff.Length + 1:
                evt.Status = IntegrationEventStatus.Retrying;
                msg.LastError = result.Error;
                msg.NextAttemptAt = _clock.Now + Backoff[Math.Min(msg.Attempts - 1, Backoff.Length - 1)];
                break;
            default:
                evt.Status = IntegrationEventStatus.Failed;
                evt.CompletedAt = _clock.Now;
                msg.LastError = result.Error;
                msg.DeadLettered = true;
                await EscalateFailureAsync(msg, provider, result.Error, ct);
                break;
        }

        await _log.InsertAsync(evt, cancellationToken: ct);
        await _outbox.UpdateAsync(msg, cancellationToken: ct);
        await uow.CompleteAsync(ct);
    }

    private async Task<(string Provider, IntegrationResult<InsuranceReferralAccepted> Result, string Summary, string? CaseRef)> DispatchAsync(
        OutboxMessage msg, IntegrationContext ctx, CancellationToken ct)
    {
        switch (msg.EventType)
        {
            case OutboxEventTypes.InsuranceReferral:
            {
                var p = Deserialize<InsuranceReferralRequest>(msg);
                return ($"insurer:{p.InsurerCode}", await _insurer.ReferCaseAsync(p, ctx, ct), $"case={p.CaseReference}; priority={p.Priority}; country={p.CountryCode}", p.CaseReference);
            }
            case OutboxEventTypes.GopRequested:
            {
                var p = Deserialize<GopRequestMessage>(msg);
                return ($"insurer:{p.InsurerCode}", await _insurer.RequestGopAsync(p, ctx, ct), $"gop={p.GopReference}; amount={p.RequestedAmount} {p.Currency}", p.CaseReference);
            }
            case OutboxEventTypes.GopIssued:
            {
                var p = Deserialize<GopTransmission>(msg);
                return ($"hospital:{p.HospitalCode}", await _gopProvider.TransmitAsync(p, ctx, ct), $"gop={p.GopReference}; amount={p.Amount} {p.Currency}", p.CaseReference);
            }
            case OutboxEventTypes.AssistanceAssigned:
            {
                var p = Deserialize<AssistanceAssignmentRequest>(msg);
                return ($"assistance:{p.ProviderCode}", await _assistance.AssignCaseAsync(p, ctx, ct), $"case={p.CaseReference}", p.CaseReference);
            }
            case OutboxEventTypes.HospitalAdmissionRequested:
            {
                var p = Deserialize<HospitalAdmissionRequest>(msg);
                return ($"hospital:{p.HospitalCode}", await _hospitals.RequestAdmissionAsync(p, ctx, ct), $"case={p.CaseReference}; priority={p.Priority}", p.CaseReference);
            }
            case OutboxEventTypes.EvacuationProviderRequested:
            {
                var p = Deserialize<EvacuationProviderRequest>(msg);
                return ($"evacuation:{p.ProviderCode}", await _evacuation.RequestAsync(p, ctx, ct), $"case={p.CaseReference}; mode={p.TransportMode}", p.CaseReference);
            }
            case OutboxEventTypes.CoverageActivated:
            {
                var p = Deserialize<CoverageActivatedPayload>(msg);
                return ($"insurer:{p.InsurerCode}", await _insurer.NotifyCoverageActivatedAsync(new CoverageNotice(p.InsurerCode, p.CertificateNumber, p.CountryCode, p.ValidFrom), ctx, ct),
                    $"certificate={p.CertificateNumber}; country={p.CountryCode}", null);
            }
            default:
                return ("unknown", IntegrationResult<InsuranceReferralAccepted>.Fail(IntegrationOutcome.PermanentFailure, $"No handler for {msg.EventType}"), msg.EventType, null);
        }
    }

    /// <summary>Applies the business consequence of an external response (external references, rejections).</summary>
    private async Task ApplyResultAsync(OutboxMessage msg, IntegrationResult<InsuranceReferralAccepted> result, CancellationToken ct)
    {
        if (msg.CaseId is null) return;
        var reference = result.ExternalReference ?? result.Value?.ExternalReference;
        switch (msg.EventType)
        {
            case OutboxEventTypes.InsuranceReferral when result.IsSuccess:
                await _references.SetCaseInsurerReferenceIfEmptyAsync(msg.CaseId.Value, reference, ct);
                break;
            case OutboxEventTypes.InsuranceReferral when result.Outcome == IntegrationOutcome.Rejected:
                var c = await _cases.FindAsync(msg.CaseId.Value, cancellationToken: ct);
                if (c is not null && c.IsActive && c.ReferralStatus is InsuranceReferralStatus.Referred or InsuranceReferralStatus.Acknowledged)
                {
                    var system = new ActorScope { Name = "Integration gateway", IsSystem = true, Roles = new HashSet<string>() };
                    await _partner.ApplyInsurerResponseAsync(c, system, InsuranceReferralStatus.Rejected, null, $"Insurer system rejected the referral: {result.Error}");
                }
                break;
            case OutboxEventTypes.GopRequested when result.IsSuccess:
                await _references.SetGopReferenceIfEmptyAsync(Deserialize<GopRequestMessage>(msg).GopId, reference, ct);
                break;
            case OutboxEventTypes.HospitalAdmissionRequested when result.IsSuccess:
                var hospitalCase = await _cases.FindAsync(msg.CaseId.Value, cancellationToken: ct);
                await _references.SetAdmissionReferenceIfEmptyAsync(msg.CaseId.Value, hospitalCase?.HospitalId, reference, ct);
                break;
            case OutboxEventTypes.AssistanceAssigned when result.IsSuccess:
                await _references.SetCaseAssistanceReferenceIfEmptyAsync(msg.CaseId.Value, reference, ct);
                break;
        }
    }

    private async Task EscalateFailureAsync(OutboxMessage msg, string provider, string? error, CancellationToken ct)
    {
        _logger.LogWarning("Outbox message {OutboxId} ({EventType}) dead-lettered after {Attempts} attempts", msg.Id, msg.EventType, msg.Attempts);
        var data = new Dictionary<string, string?> { ["detail"] = $"{msg.EventType} to {provider} failed after {msg.Attempts} attempt(s): {error}", ["caseReference"] = "-" };
        if (msg.CaseId.HasValue && await _cases.FindAsync(msg.CaseId.Value, cancellationToken: ct) is { } c)
        {
            data["caseReference"] = c.ReferenceNumber;
            await _workflow.AddTimelineAsync(c, TimelineCatalog.IntegrationFailure, CaseVisibility.Internal, ActorScope.System,
                $"{msg.EventType} to {provider} could not be delivered ({error}). Contact the counterpart directly.");
            await _workflow.PublishChangedAsync(c, "IntegrationFailure", CaseVisibility.Internal);
        }
        await _notifications.NotifyRoleAsync(NotificationTemplates.IntegrationFailure, MaakomRoles.OperationsSupervisor, null, data, msg.CaseId);
    }

    private async Task MarkFailureAsync(Guid id, IntegrationOutcome outcome, string error)
    {
        using var uow = _uow.Begin(requiresNew: true, isTransactional: true);
        var msg = await _outbox.FindAsync(id);
        if (msg is null || msg.ProcessedAt.HasValue) return;
        msg.Attempts++;
        msg.LastError = error.Length > 1000 ? error[..1000] : error;
        if (msg.Attempts > Backoff.Length) msg.DeadLettered = true;
        else msg.NextAttemptAt = _clock.Now + Backoff[Math.Min(msg.Attempts - 1, Backoff.Length - 1)];
        await _outbox.UpdateAsync(msg);
        await uow.CompleteAsync();
    }

    private static T Deserialize<T>(OutboxMessage msg) => JsonSerializer.Deserialize<T>(msg.Payload, JsonDefaults.Options)!;
}
