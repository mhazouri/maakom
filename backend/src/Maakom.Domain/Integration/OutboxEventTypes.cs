namespace Maakom.Integration;

/// <summary>Event types written to the transactional outbox and dispatched to external (simulated) systems.</summary>
public static class OutboxEventTypes
{
    public const string CoverageActivated = "coverage.activated";
    public const string InsuranceReferral = "insurance.referral";
    public const string GopRequested = "gop.requested";
    public const string GopIssued = "gop.issued";
    public const string AssistanceAssigned = "assistance.assigned";
    public const string HospitalAdmissionRequested = "hospital.admission-requested";
    public const string EvacuationProviderRequested = "evacuation.provider-requested";
}

/// <summary>Inbox sources used for deduplication.</summary>
public static class InboxSources
{
    public const string BorderControl = "border-control";
    public const string Insurer = "insurer";
    public const string Hospital = "hospital";
    public const string Evacuation = "evacuation-provider";
    public const string Gateway = "messaging-gateway";
    public const string OutboxHandler = "outbox-handler";
}
