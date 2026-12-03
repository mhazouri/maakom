export type Tone = 'neutral' | 'info' | 'brand' | 'success' | 'warning' | 'danger' | 'violet' | 'critical' | 'outline';

/** Colour semantics per server enum value (same meaning everywhere in the portal). */
export const STATUS_TONES: Record<string, Record<string, Tone>> = {
  EmergencyCaseStatus: {
    New: 'danger',
    Acknowledged: 'warning',
    Assigned: 'info',
    InProgress: 'brand',
    Resolved: 'success',
    Closed: 'neutral',
    Cancelled: 'outline'
  },
  CasePriority: { Critical: 'critical', High: 'danger', Medium: 'warning', Low: 'neutral' },
  CoverageVerificationStatus: { Pending: 'warning', Eligible: 'success', Ineligible: 'danger', UnderReview: 'info', ExceptionalApproval: 'violet' },
  InsuranceReferralStatus: { NotReferred: 'neutral', Referred: 'warning', Acknowledged: 'info', Accepted: 'success', Rejected: 'danger' },
  GopStatus: {
    NotRequired: 'neutral',
    Requested: 'warning',
    UnderReview: 'info',
    Approved: 'brand',
    Issued: 'success',
    Rejected: 'danger',
    Cancelled: 'outline',
    Expired: 'outline'
  },
  TreatmentStatus: { Pending: 'neutral', HospitalIdentified: 'info', Accepted: 'brand', Admitted: 'violet', UnderTreatment: 'violet', Discharged: 'success' },
  EvacuationStatus: {
    NotRequired: 'neutral',
    Requested: 'warning',
    MedicalReview: 'info',
    Approved: 'brand',
    Scheduled: 'violet',
    InTransit: 'violet',
    Arrived: 'success',
    Completed: 'success',
    Cancelled: 'outline'
  },
  CitizenCoverageStatus: { Inactive: 'neutral', PendingVerification: 'warning', Active: 'success', Expired: 'outline', Terminated: 'danger' },
  HospitalAdmissionStatus: {
    Proposed: 'neutral',
    Requested: 'warning',
    Accepted: 'success',
    Declined: 'danger',
    Admitted: 'violet',
    Discharged: 'success',
    Cancelled: 'outline'
  },
  EscalationStatus: { Open: 'danger', Acknowledged: 'warning', Resolved: 'success' },
  ExceptionalRequestStatus: { Submitted: 'warning', UnderReview: 'info', Approved: 'success', Rejected: 'danger', Withdrawn: 'outline' },
  FitToFlyDecision: { Pending: 'warning', FitToFly: 'success', FitToFlyWithMedicalEscort: 'brand', NotFitToFly: 'danger' },
  FinancialApprovalStatus: { Pending: 'warning', Approved: 'success', Rejected: 'danger' },
  EvacuationSegmentStatus: { Planned: 'neutral', InProgress: 'violet', Completed: 'success', Cancelled: 'outline' },
  CaseVisibility: { Citizen: 'brand', Partner: 'info', Internal: 'neutral' },
  SlaStatus: { Running: 'info', Warning: 'warning', Breached: 'danger', Met: 'success', Cancelled: 'outline', Paused: 'neutral' },
  DeliveryStatus: { Pending: 'warning', Sent: 'info', Delivered: 'success', Failed: 'danger', Retrying: 'warning', Simulated: 'brand' },
  IntegrationEventStatus: { Pending: 'warning', Succeeded: 'success', Retrying: 'warning', Failed: 'danger', Duplicate: 'neutral', Rejected: 'danger' },
  MessageDeliveryStatus: { Sent: 'neutral', Delivered: 'info', Read: 'success' },
  InsurancePolicyStatus: { Draft: 'neutral', Active: 'success', Retired: 'outline' },
  BorderEventStatus: { Processed: 'success', Duplicate: 'neutral', OutOfOrder: 'warning', Ignored: 'outline', Received: 'info', Failed: 'danger' }
};

/** Pure helper (unit tested). Unknown values are neutral. */
export function toneFor(enumName: string, value: string | null | undefined): Tone {
  if (!value) return 'neutral';
  return STATUS_TONES[enumName]?.[value] ?? 'neutral';
}

/** The six case lifecycles shown in the case header. */
export const LIFECYCLES = [
  { field: 'status', enumName: 'EmergencyCaseStatus', label: 'lifecycle.case' },
  { field: 'coverageStatus', enumName: 'CoverageVerificationStatus', label: 'lifecycle.coverage' },
  { field: 'referralStatus', enumName: 'InsuranceReferralStatus', label: 'lifecycle.referral' },
  { field: 'gopStatus', enumName: 'GopStatus', label: 'lifecycle.gop' },
  { field: 'treatmentStatus', enumName: 'TreatmentStatus', label: 'lifecycle.treatment' },
  { field: 'evacuationStatus', enumName: 'EvacuationStatus', label: 'lifecycle.evacuation' }
] as const;
