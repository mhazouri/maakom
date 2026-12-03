using Maakom.Common;
using static Maakom.Cases.EmergencyCaseStatus;

namespace Maakom.Cases;

/// <summary>The six coordinated, independent state machines of an emergency case.</summary>
public static class CaseStateMachines
{
    public static readonly StateMachine<EmergencyCaseStatus> Case = new(CaseStateMachine.Case, new()
    {
        [New] = [Acknowledged, Assigned, Cancelled],
        [Acknowledged] = [Assigned, Cancelled],
        [Assigned] = [InProgress, Cancelled],
        [InProgress] = [Resolved, Cancelled],
        [Resolved] = [Closed, InProgress],   // InProgress = reopen with reason
        [Closed] = [InProgress],             // reopen of an eligible closed case with audited reason
        [Cancelled] = []
    });

    public static readonly StateMachine<CoverageVerificationStatus> Coverage = new(CaseStateMachine.Coverage, new()
    {
        [CoverageVerificationStatus.Pending] = [CoverageVerificationStatus.Eligible, CoverageVerificationStatus.Ineligible, CoverageVerificationStatus.UnderReview],
        [CoverageVerificationStatus.UnderReview] = [CoverageVerificationStatus.Eligible, CoverageVerificationStatus.Ineligible, CoverageVerificationStatus.ExceptionalApproval],
        [CoverageVerificationStatus.Eligible] = [CoverageVerificationStatus.UnderReview],
        // An ineligible case may be sent for exceptional (ex-gratia) review; it is never auto-approved.
        [CoverageVerificationStatus.Ineligible] = [CoverageVerificationStatus.UnderReview, CoverageVerificationStatus.Eligible],
        [CoverageVerificationStatus.ExceptionalApproval] = []
    });

    public static readonly StateMachine<InsuranceReferralStatus> Referral = new(CaseStateMachine.Referral, new()
    {
        [InsuranceReferralStatus.NotReferred] = [InsuranceReferralStatus.Referred],
        [InsuranceReferralStatus.Referred] = [InsuranceReferralStatus.Acknowledged, InsuranceReferralStatus.Accepted, InsuranceReferralStatus.Rejected],
        [InsuranceReferralStatus.Acknowledged] = [InsuranceReferralStatus.Accepted, InsuranceReferralStatus.Rejected],
        [InsuranceReferralStatus.Accepted] = [],
        // After a rejection the operations centre may refer the case again (e.g. to another insurer or after an exceptional approval).
        [InsuranceReferralStatus.Rejected] = [InsuranceReferralStatus.Referred]
    });

    public static readonly StateMachine<GopStatus> Gop = new(CaseStateMachine.Gop, new()
    {
        [GopStatus.NotRequired] = [GopStatus.Requested],
        [GopStatus.Requested] = [GopStatus.UnderReview, GopStatus.Approved, GopStatus.Rejected, GopStatus.Cancelled],
        [GopStatus.UnderReview] = [GopStatus.Approved, GopStatus.Rejected, GopStatus.Cancelled],
        [GopStatus.Approved] = [GopStatus.Issued, GopStatus.Cancelled],
        [GopStatus.Issued] = [GopStatus.Cancelled, GopStatus.Expired, GopStatus.Requested],
        [GopStatus.Rejected] = [GopStatus.Requested],
        [GopStatus.Cancelled] = [GopStatus.Requested],
        [GopStatus.Expired] = [GopStatus.Requested]
    });

    public static readonly StateMachine<TreatmentStatus> Treatment = new(CaseStateMachine.Treatment, new()
    {
        [TreatmentStatus.Pending] = [TreatmentStatus.HospitalIdentified, TreatmentStatus.Admitted],
        [TreatmentStatus.HospitalIdentified] = [TreatmentStatus.Accepted, TreatmentStatus.Pending, TreatmentStatus.HospitalIdentified],
        [TreatmentStatus.Accepted] = [TreatmentStatus.Admitted, TreatmentStatus.HospitalIdentified],
        [TreatmentStatus.Admitted] = [TreatmentStatus.UnderTreatment, TreatmentStatus.Discharged],
        [TreatmentStatus.UnderTreatment] = [TreatmentStatus.Discharged],
        [TreatmentStatus.Discharged] = [TreatmentStatus.Admitted]
    });

    public static readonly StateMachine<EvacuationStatus> Evacuation = new(CaseStateMachine.Evacuation, new()
    {
        [EvacuationStatus.NotRequired] = [EvacuationStatus.Requested],
        [EvacuationStatus.Requested] = [EvacuationStatus.MedicalReview, EvacuationStatus.Cancelled],
        [EvacuationStatus.MedicalReview] = [EvacuationStatus.Approved, EvacuationStatus.Cancelled],
        [EvacuationStatus.Approved] = [EvacuationStatus.Scheduled, EvacuationStatus.Cancelled],
        [EvacuationStatus.Scheduled] = [EvacuationStatus.InTransit, EvacuationStatus.Cancelled],
        [EvacuationStatus.InTransit] = [EvacuationStatus.Arrived],
        [EvacuationStatus.Arrived] = [EvacuationStatus.Completed],
        [EvacuationStatus.Completed] = [],
        [EvacuationStatus.Cancelled] = [EvacuationStatus.Requested]
    });

    public static bool IsActive(EmergencyCaseStatus status) =>
        status is New or Acknowledged or Assigned or InProgress;

    public static bool IsEvacuationActive(EvacuationStatus status) =>
        status is EvacuationStatus.Requested or EvacuationStatus.MedicalReview or EvacuationStatus.Approved
            or EvacuationStatus.Scheduled or EvacuationStatus.InTransit or EvacuationStatus.Arrived;
}
