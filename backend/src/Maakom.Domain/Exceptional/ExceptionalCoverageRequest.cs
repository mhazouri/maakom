using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Exceptional;

/// <summary>
/// Ex-gratia (exceptional) coverage request. Never auto-approved: an authorised reviewer must decide and record a reason.
/// The funding model is configurable and subject to future authorisation; no national fund is assumed.
/// </summary>
public class ExceptionalCoverageRequest : FullAuditedAggregateRoot<Guid>
{
    public string Reference { get; private set; } = default!;
    public Guid CaseId { get; private set; }
    public string CaseReference { get; private set; } = default!;
    public string Reason { get; private set; } = default!;
    public string Justification { get; private set; } = default!;
    public decimal? EstimatedAmount { get; private set; }
    public string? Currency { get; private set; }
    public ExceptionalRequestStatus Status { get; private set; }
    public Guid RequestedByUserId { get; private set; }
    public string RequestedByName { get; private set; } = default!;
    public DateTime SubmittedAt { get; private set; }
    public Guid? ReviewerUserId { get; private set; }
    public string? ReviewerName { get; private set; }
    public DateTime? ReviewStartedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public string? DecisionReason { get; private set; }
    public decimal? ApprovedAmount { get; private set; }
    public string? FinancialAuthorizationReference { get; private set; }
    public string? FundingSource { get; private set; }

    protected ExceptionalCoverageRequest() { }

    public ExceptionalCoverageRequest(Guid id, string reference, Guid caseId, string caseReference, string reason, string justification,
        decimal? estimatedAmount, string? currency, Guid requestedBy, string requestedByName, DateTime at) : base(id)
    {
        Reference = reference;
        CaseId = caseId;
        CaseReference = caseReference;
        Reason = Check.NotNullOrWhiteSpace(reason, nameof(reason), 1000);
        Justification = Check.NotNullOrWhiteSpace(justification, nameof(justification), 4000);
        EstimatedAmount = estimatedAmount;
        Currency = currency?.ToUpperInvariant();
        RequestedByUserId = requestedBy;
        RequestedByName = requestedByName;
        SubmittedAt = at;
        Status = ExceptionalRequestStatus.Submitted;
    }

    public bool IsPending => Status is ExceptionalRequestStatus.Submitted or ExceptionalRequestStatus.UnderReview;

    public void StartReview(Guid reviewerId, string reviewerName, DateTime at)
    {
        EnsureStatus(ExceptionalRequestStatus.Submitted);
        ReviewerUserId = reviewerId;
        ReviewerName = reviewerName;
        ReviewStartedAt = at;
        Status = ExceptionalRequestStatus.UnderReview;
    }

    public void Approve(Guid reviewerId, string reviewerName, string decisionReason, decimal? approvedAmount, string? authorizationRef, string? fundingSource, DateTime at)
    {
        EnsurePending();
        if (reviewerId == RequestedByUserId)
        {
            throw new BusinessException(MaakomErrorCodes.NotAuthorizedForCase).WithData("detail", "Segregation of duties: requester cannot approve.");
        }
        ReviewerUserId = reviewerId;
        ReviewerName = reviewerName;
        DecisionReason = Check.NotNullOrWhiteSpace(decisionReason, nameof(decisionReason), 1000);
        ApprovedAmount = approvedAmount;
        FinancialAuthorizationReference = authorizationRef;
        FundingSource = fundingSource;
        DecidedAt = at;
        Status = ExceptionalRequestStatus.Approved;
    }

    public void Reject(Guid reviewerId, string reviewerName, string decisionReason, DateTime at)
    {
        EnsurePending();
        ReviewerUserId = reviewerId;
        ReviewerName = reviewerName;
        DecisionReason = Check.NotNullOrWhiteSpace(decisionReason, nameof(decisionReason), 1000);
        DecidedAt = at;
        Status = ExceptionalRequestStatus.Rejected;
    }

    public void Withdraw(string reason, DateTime at)
    {
        EnsurePending();
        DecisionReason = reason;
        DecidedAt = at;
        Status = ExceptionalRequestStatus.Withdrawn;
    }

    private void EnsurePending()
    {
        if (!IsPending) ThrowInvalid(ExceptionalRequestStatus.Approved);
    }

    private void EnsureStatus(ExceptionalRequestStatus expected)
    {
        if (Status != expected) ThrowInvalid(ExceptionalRequestStatus.UnderReview);
    }

    private void ThrowInvalid(ExceptionalRequestStatus to) =>
        throw new BusinessException(MaakomErrorCodes.InvalidTransition)
            .WithData("machine", "ExceptionalCoverage").WithData("from", Status.ToString()).WithData("to", to.ToString());
}
