namespace Maakom.Cases;

/// <summary>Overall emergency case lifecycle. Independent of coverage, referral, GOP, treatment and evacuation lifecycles.</summary>
public enum EmergencyCaseStatus
{
    New = 0,
    Acknowledged = 1,
    Assigned = 2,
    InProgress = 3,
    Resolved = 4,
    Closed = 5,
    Cancelled = 6
}

public enum CoverageVerificationStatus
{
    Pending = 0,
    Eligible = 1,
    Ineligible = 2,
    UnderReview = 3,
    ExceptionalApproval = 4
}

public enum InsuranceReferralStatus
{
    NotReferred = 0,
    Referred = 1,
    Acknowledged = 2,
    Accepted = 3,
    Rejected = 4
}

public enum GopStatus
{
    NotRequired = 0,
    Requested = 1,
    UnderReview = 2,
    Approved = 3,
    Issued = 4,
    Rejected = 5,
    Cancelled = 6,
    Expired = 7
}

public enum TreatmentStatus
{
    Pending = 0,
    HospitalIdentified = 1,
    Accepted = 2,
    Admitted = 3,
    UnderTreatment = 4,
    Discharged = 5
}

public enum EvacuationStatus
{
    NotRequired = 0,
    Requested = 1,
    MedicalReview = 2,
    Approved = 3,
    Scheduled = 4,
    InTransit = 5,
    Arrived = 6,
    Completed = 7,
    Cancelled = 8
}

/// <summary>Identifies which coordinated state machine a transition belongs to.</summary>
public enum CaseStateMachine
{
    Case = 0,
    Coverage = 1,
    Referral = 2,
    Gop = 3,
    Treatment = 4,
    Evacuation = 5
}

public enum CasePriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum EmergencyCategory
{
    Accident = 0,
    Cardiac = 1,
    Respiratory = 2,
    Trauma = 3,
    AcuteIllness = 4,
    Neurological = 5,
    Maternity = 6,
    MentalHealth = 7,
    Infectious = 8,
    Burns = 9,
    Poisoning = 10,
    Other = 99
}

public enum CaseSource
{
    MobileSos = 0,
    WebSos = 1,
    CrashDetection = 2,
    Embassy = 3,
    OperationsManual = 4,
    Simulator = 5
}

/// <summary>Who may see a timeline event or note.</summary>
public enum CaseVisibility
{
    /// <summary>Visible to the citizen, authorised family, partners and operations.</summary>
    Citizen = 0,
    /// <summary>Visible to operations and assigned partner organisations (insurer, assistance, embassy) but not the citizen.</summary>
    Partner = 1,
    /// <summary>Visible to the national operations centre only.</summary>
    Internal = 2
}

public enum CaseLocationSource
{
    Gps = 0,
    Manual = 1,
    Embassy = 2,
    Operations = 3,
    CrashEvent = 4
}

public enum EscalationType
{
    SlaBreach = 0,
    Manual = 1,
    SupervisorReview = 2
}

public enum EscalationStatus
{
    Open = 0,
    Acknowledged = 1,
    Resolved = 2
}
