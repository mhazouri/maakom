using Volo.Abp.Settings;
using Maakom.Cases;
using Maakom.Common;
using Maakom.Documents;
using Maakom.Notifications;
using Maakom.Permissions;
using Maakom.Settings;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Exceptional;

/// <summary>
/// Ex-gratia (exceptional) coverage workflow: request with reason and documents → authorised reviewer → approve/reject with recorded reason
/// → case workflow continues. Never automatic; segregation of duties prevents self-approval. Funding model is configurable.
/// </summary>
[Authorize]
public class ExceptionalCoverageAppService : MaakomAppService
{
    private readonly IRepository<ExceptionalCoverageRequest, Guid> _requests;
    private readonly IRepository<Attachment, Guid> _attachments;
    private readonly NotificationManager _notifications;
    private readonly ReferenceGenerator _references;

    public ExceptionalCoverageAppService(IRepository<ExceptionalCoverageRequest, Guid> requests, IRepository<Attachment, Guid> attachments,
        NotificationManager notifications, ReferenceGenerator references)
    {
        _requests = requests;
        _attachments = attachments;
        _notifications = notifications;
        _references = references;
    }

    [Authorize(MaakomPermissions.Exceptional.Request)]
    public async Task<ExceptionalRequestDto> SubmitAsync(Guid id, ExceptionalRequestInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Exceptional.Request);
        if (!actor.IsNationalOperations) Forbid();
        c.EnsureActive();
        if (c.CoverageStatus != CoverageVerificationStatus.Ineligible) throw new BusinessException(MaakomErrorCodes.CoverageNotIneligible);
        if (await _requests.AnyAsync(r => r.CaseId == c.Id && (r.Status == ExceptionalRequestStatus.Submitted || r.Status == ExceptionalRequestStatus.UnderReview)))
        {
            throw new BusinessException(MaakomErrorCodes.ExceptionalRequestPending);
        }

        var request = new ExceptionalCoverageRequest(GuidGenerator.Create(), await _references.NextExceptionalReferenceAsync(), c.Id, c.ReferenceNumber,
            input.Reason, input.Justification, input.EstimatedAmount, input.Currency, actor.UserId!.Value, actor.Name, Clock.Now);
        await _requests.InsertAsync(request);

        foreach (var attachmentId in input.SupportingAttachmentIds.Distinct())
        {
            var a = await _attachments.FindAsync(attachmentId);
            Require(a is not null && a.CaseId == c.Id, "Supporting documents must belong to the case.");
            a!.Description = $"{a.Description} [Exceptional request {request.Reference}]".Trim();
            await _attachments.UpdateAsync(a);
        }

        var change = c.ChangeCoverageStatus(CoverageVerificationStatus.UnderReview, $"Exceptional coverage requested ({request.Reference})");
        await Workflow.RecordTransitionAsync(c, change, input.Reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.ExceptionalRequested, CaseVisibility.Partner, actor, $"{request.Reference}: {input.Reason}");
        await _notifications.NotifyRoleAsync(NotificationTemplates.ExceptionalRequestSubmitted, MaakomRoles.ExceptionalCoverageApprover, null,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["reference"] = request.Reference, ["reason"] = input.Reason }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Exceptional.Submitted", nameof(ExceptionalCoverageRequest), request.Id, c.Id,
            $"ref={request.Reference}; amount={input.EstimatedAmount} {input.Currency}; documents={input.SupportingAttachmentIds.Count}", input.Reason);
        await Workflow.SaveAsync(c, "ExceptionalRequested", CaseVisibility.Partner);
        return CaseViewBuilder.MapExceptional(request, c);
    }

    [Authorize(MaakomPermissions.Exceptional.Default)]
    public async Task<PagedResultDto<ExceptionalRequestDto>> GetListAsync(PagedResultRequestDto input, ExceptionalRequestStatus? status = null)
    {
        var actor = await GetActorAsync();
        if (!actor.SeesAllCases) Forbid();
        var q = await _requests.GetQueryableAsync();
        if (status.HasValue) q = q.Where(r => r.Status == status);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderBy(r => r.Status == ExceptionalRequestStatus.Submitted || r.Status == ExceptionalRequestStatus.UnderReview ? 0 : 1)
            .ThenByDescending(r => r.SubmittedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        var caseIds = list.Select(r => r.CaseId).ToList();
        var cases = (await CaseRepository.GetListAsync(c => caseIds.Contains(c.Id))).ToDictionary(c => c.Id);
        return new PagedResultDto<ExceptionalRequestDto>(total, list.Select(r => CaseViewBuilder.MapExceptional(r, cases.GetValueOrDefault(r.CaseId))).ToList());
    }

    [Authorize(MaakomPermissions.Exceptional.Default)]
    public async Task<ExceptionalRequestDto> GetAsync(Guid id)
    {
        var actor = await GetActorAsync();
        if (!actor.SeesAllCases) Forbid();
        var r = await _requests.GetAsync(id);
        var c = await CaseRepository.GetAsync(r.CaseId);
        var dto = CaseViewBuilder.MapExceptional(r, c);
        dto.SupportingDocuments = (await _attachments.GetListAsync(a => a.CaseId == c.Id))
            .Where(a => AccessPolicy.CanDownload(a, c, actor)).Select(CaseViewBuilder.MapAttachment).ToList();
        return dto;
    }

    [Authorize(MaakomPermissions.Exceptional.Review)]
    public async Task<ExceptionalRequestDto> StartReviewAsync(Guid id)
    {
        var actor = await GetActorAsync();
        var r = await _requests.GetAsync(id);
        r.StartReview(actor.UserId!.Value, actor.Name, Clock.Now);
        await _requests.UpdateAsync(r);
        var c = await CaseRepository.GetAsync(r.CaseId);
        await Audit.LogAsync(actor, "Exceptional.ReviewStarted", nameof(ExceptionalCoverageRequest), r.Id, r.CaseId);
        await Workflow.PublishChangedAsync(c, "ExceptionalReview", CaseVisibility.Internal);
        return CaseViewBuilder.MapExceptional(r, c);
    }

    /// <summary>Approves or rejects with a recorded reason; on approval the case coverage moves to ExceptionalApproval and work continues.</summary>
    [Authorize(MaakomPermissions.Exceptional.Review)]
    public async Task<ExceptionalRequestDto> DecideAsync(Guid id, ExceptionalDecisionInput input)
    {
        var actor = await GetActorAsync();
        if (!actor.HasRole(MaakomRoles.ExceptionalCoverageApprover)) Forbid();
        var r = await _requests.GetAsync(id);
        var c = await CaseRepository.GetAsync(r.CaseId);
        var funding = input.FundingSource ?? await SettingProvider.GetOrNullAsync(MaakomSettingNames.ExceptionalFundingModel);

        if (input.Approve)
        {
            r.Approve(actor.UserId!.Value, actor.Name, input.DecisionReason, input.ApprovedAmount, input.FinancialAuthorizationReference, funding, Clock.Now);
            if (c.CoverageStatus == CoverageVerificationStatus.UnderReview)
            {
                var change = c.ChangeCoverageStatus(CoverageVerificationStatus.ExceptionalApproval, $"Exceptional approval {r.Reference}: {input.DecisionReason}");
                await Workflow.RecordTransitionAsync(c, change, input.DecisionReason, actor);
            }
            await Workflow.AddTimelineAsync(c, TimelineCatalog.ExceptionalApproved, CaseVisibility.Citizen, actor,
                "Exceptional coverage was approved for this emergency.", "تمت الموافقة على تغطية استثنائية لهذه الحالة الطارئة.");
        }
        else
        {
            r.Reject(actor.UserId!.Value, actor.Name, input.DecisionReason, Clock.Now);
            if (c.CoverageStatus == CoverageVerificationStatus.UnderReview)
            {
                var change = c.ChangeCoverageStatus(CoverageVerificationStatus.Ineligible, $"Exceptional request {r.Reference} rejected: {input.DecisionReason}");
                await Workflow.RecordTransitionAsync(c, change, input.DecisionReason, actor);
            }
            await Workflow.AddTimelineAsync(c, TimelineCatalog.ExceptionalRejected, CaseVisibility.Partner, actor, input.DecisionReason);
        }
        await _requests.UpdateAsync(r);

        var data = new Dictionary<string, string?>
        {
            ["caseReference"] = c.ReferenceNumber, ["reference"] = r.Reference,
            ["decisionEn"] = input.Approve ? "approved" : "rejected", ["decisionAr"] = input.Approve ? "تمت الموافقة" : "مرفوض",
            ["reason"] = input.DecisionReason
        };
        await _notifications.NotifyUsersAsync(NotificationTemplates.ExceptionalDecision, [r.RequestedByUserId], data, c.Id, c.ReferenceNumber);
        if (c.AssignedOfficerId.HasValue && c.AssignedOfficerId != r.RequestedByUserId)
            await _notifications.NotifyUsersAsync(NotificationTemplates.ExceptionalDecision, [c.AssignedOfficerId.Value], data, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, input.Approve ? "Exceptional.Approved" : "Exceptional.Rejected", nameof(ExceptionalCoverageRequest), r.Id, c.Id,
            $"ref={r.Reference}; amount={input.ApprovedAmount}; authorisation={input.FinancialAuthorizationReference}; funding={funding}", input.DecisionReason);
        await Workflow.SaveAsync(c, "ExceptionalDecision");
        return CaseViewBuilder.MapExceptional(r, c);
    }
}
