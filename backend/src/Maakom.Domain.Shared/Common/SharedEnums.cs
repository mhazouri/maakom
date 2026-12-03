namespace Maakom.Organizations
{
    public enum OrganizationType
    {
        OperationsCenter = 0,
        InsuranceCompany = 1,
        AssistanceProvider = 2,
        Embassy = 3,
        EvacuationProvider = 4,
        Hospital = 5,
        Regulator = 6,
        GovernmentAuthority = 7,
        PlatformAdministration = 8
    }
}

namespace Maakom.Citizens
{
    public enum Gender
    {
        Male = 0,
        Female = 1
    }

    public enum FamilyRelationship
    {
        Spouse = 0,
        Son = 1,
        Daughter = 2,
        Father = 3,
        Mother = 4,
        Brother = 5,
        Sister = 6,
        Other = 9
    }

    /// <summary>Location sharing is opt-in. Continuous location is never collected by default.</summary>
    public enum LocationSharingPreference
    {
        /// <summary>Location is attached only when the citizen submits an emergency request (default).</summary>
        OnEmergencyOnly = 0,
        /// <summary>Citizen additionally allows location updates while an emergency case is active.</summary>
        DuringActiveCase = 1,
        /// <summary>No GPS location is shared; the citizen may still type a manual location.</summary>
        Never = 2
    }

    public enum DevicePlatform
    {
        Android = 0,
        IOS = 1,
        Web = 2
    }
}

namespace Maakom.Travel
{
    public enum BorderCrossingDirection
    {
        Departure = 0,
        Arrival = 1
    }

    public enum BorderEventProcessingStatus
    {
        Received = 0,
        Processed = 1,
        Duplicate = 2,
        OutOfOrder = 3,
        Ignored = 4,
        Failed = 5
    }

    public enum TravelRecordStatus
    {
        Abroad = 0,
        Returned = 1
    }

    public enum TravelRecordSource
    {
        BorderEvent = 0,
        SelfRegistered = 1
    }
}

namespace Maakom.Insurance
{
    public enum CitizenCoverageStatus
    {
        Inactive = 0,
        PendingVerification = 1,
        Active = 2,
        Expired = 3,
        Terminated = 4
    }

    public enum InsurancePolicyStatus
    {
        Draft = 0,
        Active = 1,
        Retired = 2
    }

    public enum CoverageTerminationRule
    {
        /// <summary>Coverage ends when the citizen re-enters Saudi Arabia (plus the configured grace period).</summary>
        OnReturnToKingdom = 0,
        /// <summary>Coverage ends after a fixed number of days from departure.</summary>
        FixedDuration = 1
    }

    public enum InsurerAllocationStrategy
    {
        /// <summary>One configured insurer covers every traveller.</summary>
        SingleInsurer = 0,
        /// <summary>Travellers are distributed between active insurers in turn.</summary>
        RoundRobin = 1,
        /// <summary>Insurance pool: travellers are distributed according to each member's configured share.</summary>
        WeightedPool = 2
    }
}

namespace Maakom.Hospitals
{
    public enum HospitalAdmissionStatus
    {
        Proposed = 0,
        Requested = 1,
        Accepted = 2,
        Declined = 3,
        Admitted = 4,
        Discharged = 5,
        Cancelled = 6
    }
}

namespace Maakom.Evacuation
{
    public enum TransportMode
    {
        CommercialFlight = 0,
        CommercialFlightWithEscort = 1,
        AirAmbulance = 2,
        GroundAmbulance = 3,
        Other = 9
    }

    public enum EvacuationSegmentStatus
    {
        Planned = 0,
        InProgress = 1,
        Completed = 2,
        Cancelled = 3
    }

    /// <summary>Recorded by an authorised clinician. The platform never derives this decision.</summary>
    public enum FitToFlyDecision
    {
        Pending = 0,
        FitToFly = 1,
        FitToFlyWithMedicalEscort = 2,
        NotFitToFly = 3
    }

    public enum FinancialApprovalStatus
    {
        Pending = 0,
        Approved = 1,
        Rejected = 2
    }

    /// <summary>The fourteen operational milestones of a medical evacuation.</summary>
    public enum EvacuationMilestone
    {
        Requested = 1,
        MedicalAssessment = 2,
        FitToFlyRecorded = 3,
        FinancialApproval = 4,
        ProviderSelected = 5,
        ReceivingHospitalConfirmed = 6,
        TransportPlanning = 7,
        SegmentsScheduled = 8,
        PatientPickedUp = 9,
        TransferredToDeparture = 10,
        InTransit = 11,
        ArrivedInSaudiArabia = 12,
        ReceivingHospitalHandover = 13,
        Completed = 14
    }

    public enum TransportProviderType
    {
        AirAmbulance = 0,
        GroundAmbulance = 1,
        MedicalEscort = 2,
        MultiModal = 3
    }
}

namespace Maakom.Communication
{
    public enum ConversationType
    {
        /// <summary>Citizen (and authorised family) with the operations centre.</summary>
        CitizenOperations = 0,
        /// <summary>Operations centre with the assigned insurer / assistance provider.</summary>
        OperationsPartner = 1,
        /// <summary>Operations centre with the embassy / consulate.</summary>
        OperationsEmbassy = 2
    }

    public enum MessageType
    {
        Text = 0,
        Voice = 1,
        Image = 2,
        Document = 3,
        System = 4
    }

    public enum MessageDeliveryStatus
    {
        Sent = 0,
        Delivered = 1,
        Read = 2
    }

    public enum ParticipantKind
    {
        Citizen = 0,
        Operations = 1,
        Partner = 2,
        Embassy = 3,
        System = 4
    }
}

namespace Maakom.Documents
{
    public enum AttachmentCategory
    {
        MedicalReport = 0,
        Identity = 1,
        Photo = 2,
        VoiceRecording = 3,
        GuaranteeOfPayment = 4,
        MedicalClearance = 5,
        Supporting = 6,
        Other = 9
    }
}

namespace Maakom.Notifications
{
    public enum NotificationChannel
    {
        InApp = 0,
        Push = 1,
        Sms = 2,
        WhatsApp = 3,
        Email = 4
    }

    public enum DeliveryStatus
    {
        Pending = 0,
        Sent = 1,
        Delivered = 2,
        Failed = 3,
        Retrying = 4,
        Simulated = 5
    }
}

namespace Maakom.Sla
{
    public enum SlaAction
    {
        RequestPersistence = 0,
        CriticalAcknowledgement = 1,
        Acknowledgement = 2,
        InitialCitizenContact = 3,
        InsuranceReferral = 4,
        InsuranceAcknowledgement = 5,
        CriticalCaseUpdate = 6,
        RegularCaseUpdate = 7,
        EvacuationUpdate = 8
    }

    public enum SlaInstanceStatus
    {
        Running = 0,
        Warning = 1,
        Met = 2,
        Breached = 3,
        Cancelled = 4
    }
}

namespace Maakom.Exceptional
{
    public enum ExceptionalRequestStatus
    {
        Submitted = 0,
        UnderReview = 1,
        Approved = 2,
        Rejected = 3,
        Withdrawn = 4
    }
}

namespace Maakom.Integration
{
    public enum IntegrationDirection
    {
        Inbound = 0,
        Outbound = 1
    }

    public enum IntegrationEventStatus
    {
        Pending = 0,
        Succeeded = 1,
        Retrying = 2,
        Failed = 3,
        Duplicate = 4,
        Rejected = 5
    }

    /// <summary>Behaviour of a simulated external provider (configurable in the Integration Simulator).</summary>
    public enum SimulatedBehavior
    {
        Success = 0,
        Reject = 1,
        Delay = 2,
        TemporaryFailure = 3,
        PermanentFailure = 4,
        Manual = 5
    }
}

namespace Maakom.Crash
{
    public enum CrashEventStatus
    {
        PendingConfirmation = 0,
        Confirmed = 1,
        Cancelled = 2,
        TimedOut = 3
    }
}

namespace Maakom.Content
{
    public enum ContentType
    {
        Awareness = 0,
        Faq = 1
    }
}
