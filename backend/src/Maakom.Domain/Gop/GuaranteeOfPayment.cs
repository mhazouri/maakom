using Maakom.Cases;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Gop;

/// <summary>
/// Guarantee of Payment record. In the demonstration environment GOPs are simulated and the generated PDF is marked
/// "DEMO – NOT A VALID FINANCIAL GUARANTEE".
/// </summary>
public class GuaranteeOfPayment : FullAuditedAggregateRoot<Guid>
{
    public string Reference { get; private set; } = default!;
    public Guid CaseId { get; private set; }
    public string CaseReference { get; private set; } = default!;
    public Guid InsuranceCompanyId { get; private set; }
    public Guid HospitalId { get; private set; }
    public GopStatus Status { get; private set; }
    public decimal? RequestedAmount { get; private set; }
    public decimal? ApprovedAmount { get; private set; }
    public string Currency { get; private set; } = default!;
    public string? CoveredServices { get; set; }
    public DateTime RequestedAt { get; private set; }
    public Guid? RequestedByUserId { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public DateTime? IssueDate { get; private set; }
    public DateTime? ValidFrom { get; private set; }
    public DateTime? ValidUntil { get; private set; }
    public Guid? IssuedByUserId { get; private set; }
    public string? IssuedByName { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? ExternalReference { get; set; }
    public Guid? DocumentAttachmentId { get; set; }
    public bool IsDemonstration { get; private set; } = true;

    protected GuaranteeOfPayment() { }

    public GuaranteeOfPayment(Guid id, string reference, Guid caseId, string caseReference, Guid insurerId, Guid hospitalId,
        decimal? requestedAmount, string currency, string? coveredServices, Guid? requestedBy, DateTime at) : base(id)
    {
        Reference = reference;
        CaseId = caseId;
        CaseReference = caseReference;
        InsuranceCompanyId = insurerId;
        HospitalId = hospitalId;
        RequestedAmount = requestedAmount;
        Currency = NormalizeCurrency(currency);
        CoveredServices = coveredServices;
        RequestedByUserId = requestedBy;
        RequestedAt = at;
        Status = GopStatus.Requested;
    }

    public void MarkUnderReview()
    {
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.UnderReview);
        Status = GopStatus.UnderReview;
    }

    public void Approve(decimal amount, string currency, DateTime at)
    {
        if (amount <= 0)
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Approved amount must be positive.");
        }
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.Approved);
        ApprovedAmount = amount;
        Currency = NormalizeCurrency(currency);
        DecidedAt = at;
        Status = GopStatus.Approved;
    }

    public void Issue(DateTime validFrom, DateTime validUntil, Guid? issuedBy, string? issuedByName, DateTime at)
    {
        if (validUntil <= validFrom)
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "GOP validity end must be after its start.");
        }
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.Issued);
        IssueDate = at;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        IssuedByUserId = issuedBy;
        IssuedByName = issuedByName;
        Status = GopStatus.Issued;
    }

    public void Reject(string reason, DateTime at)
    {
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.Rejected);
        RejectionReason = reason;
        DecidedAt = at;
        Status = GopStatus.Rejected;
    }

    public void Cancel(string reason)
    {
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.Cancelled);
        RejectionReason = reason;
        Status = GopStatus.Cancelled;
    }

    public void Expire()
    {
        CaseStateMachines.Gop.EnsureCanTransition(Status, GopStatus.Expired);
        Status = GopStatus.Expired;
    }

    private static string NormalizeCurrency(string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Currency must be an ISO 4217 code.");
        }
        return currency.Trim().ToUpperInvariant();
    }
}
