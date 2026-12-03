namespace Maakom.Integrations;

// ---------------------------------------------------------------------------------------------
// Provider-independent integration contracts. The platform depends only on these interfaces.
// Demonstration adapters talk to the local mock-services container; production adapters for
// Nafath, border control, insurers, hospitals and messaging gateways would implement the same
// contracts after formal onboarding. No real connectivity is claimed.
// ---------------------------------------------------------------------------------------------

#region Identity

public sealed record IdentityVerificationStart(string TransactionId, string DisplayCode, DateTime ExpiresAtUtc);

public enum IdentityVerificationState { Pending, Approved, Rejected, Expired }

public sealed record IdentityVerificationStatus(string TransactionId, IdentityVerificationState State, string NationalId);

/// <summary>National identity verification (e.g. a future Nafath integration).</summary>
public interface IIdentityVerificationProvider
{
    string ProviderName { get; }
    Task<IntegrationResult<IdentityVerificationStart>> StartAsync(string nationalId, IntegrationContext context, CancellationToken ct = default);
    Task<IntegrationResult<IdentityVerificationStatus>> GetStatusAsync(string transactionId, IntegrationContext context, CancellationToken ct = default);
}

#endregion

#region Border crossing

public sealed record BorderCrossingNotification(
    string EventId,
    string NationalId,
    string Direction,          // "Departure" | "Arrival"
    DateTime OccurredAtUtc,
    string CountryCode,        // destination (departure) or origin (arrival)
    string? PortOfEntry,
    string? TravelReference);

/// <summary>Border crossing events (push by signed webhook, with pull-based reconciliation).</summary>
public interface IBorderCrossingProvider
{
    string ProviderName { get; }
    Task<IntegrationResult<IReadOnlyList<BorderCrossingNotification>>> FetchSinceAsync(DateTime sinceUtc, IntegrationContext context, CancellationToken ct = default);
}

#endregion

#region Insurance

public sealed record EligibilityRequest(
    string InsurerCode,
    string? PolicyNumber,
    string NationalId,
    DateTime IncidentDateUtc,
    string CountryCode,
    string EmergencyCategory,
    string CaseReference);

public sealed record EligibilityResponse(string Decision, string? Reason, string? PolicyNumber);   // Decision: Eligible | Ineligible | Review

public interface IInsuranceEligibilityProvider
{
    Task<IntegrationResult<EligibilityResponse>> CheckEligibilityAsync(EligibilityRequest request, IntegrationContext context, CancellationToken ct = default);
}

public sealed record InsuranceReferralRequest(
    string InsurerCode,
    Guid CaseId,
    string CaseReference,
    string? PolicyNumber,
    string PatientDisplayName,
    string CountryCode,
    string? City,
    string Category,
    string Priority,
    string Summary);

public sealed record InsuranceReferralAccepted(string ExternalReference);

public sealed record GopRequestMessage(
    string InsurerCode,
    Guid CaseId,
    string CaseReference,
    Guid GopId,
    string GopReference,
    string HospitalName,
    decimal? RequestedAmount,
    string Currency,
    string? CoveredServices);

public sealed record CoverageNotice(string InsurerCode, string CertificateNumber, string CountryCode, DateTime ValidFromUtc);

public interface IInsuranceCaseProvider
{
    /// <summary>Registers a newly activated traveller coverage with the allocated insurer (policy administration).</summary>
    Task<IntegrationResult<InsuranceReferralAccepted>> NotifyCoverageActivatedAsync(CoverageNotice notice, IntegrationContext context, CancellationToken ct = default);
    Task<IntegrationResult<InsuranceReferralAccepted>> ReferCaseAsync(InsuranceReferralRequest request, IntegrationContext context, CancellationToken ct = default);
    Task<IntegrationResult<InsuranceReferralAccepted>> RequestGopAsync(GopRequestMessage request, IntegrationContext context, CancellationToken ct = default);
}

public sealed record AssistanceAssignmentRequest(string ProviderCode, Guid CaseId, string CaseReference, string CountryCode, string Summary);

public interface IInternationalAssistanceProvider
{
    Task<IntegrationResult<InsuranceReferralAccepted>> AssignCaseAsync(AssistanceAssignmentRequest request, IntegrationContext context, CancellationToken ct = default);
}

#endregion

#region Hospitals, GOP, evacuation

public sealed record HospitalAdmissionRequest(string HospitalCode, Guid CaseId, string CaseReference, string PatientDisplayName, string Category, string Priority);

public interface IHospitalDirectoryProvider
{
    Task<IntegrationResult<InsuranceReferralAccepted>> RequestAdmissionAsync(HospitalAdmissionRequest request, IntegrationContext context, CancellationToken ct = default);
}

public sealed record GopTransmission(string HospitalCode, string GopReference, string CaseReference, decimal Amount, string Currency, DateTime ValidUntilUtc);

public interface IGuaranteeOfPaymentProvider
{
    /// <summary>Transmits an issued GOP to the treating hospital.</summary>
    Task<IntegrationResult<InsuranceReferralAccepted>> TransmitAsync(GopTransmission gop, IntegrationContext context, CancellationToken ct = default);
}

public sealed record EvacuationProviderRequest(string ProviderCode, Guid CaseId, string CaseReference, string TransportMode, string From, string To, bool MedicalEscort);

public interface IMedicalEvacuationProvider
{
    Task<IntegrationResult<InsuranceReferralAccepted>> RequestAsync(EvacuationProviderRequest request, IntegrationContext context, CancellationToken ct = default);
}

#endregion

#region Messaging

public sealed record OutboundMessage(string Recipient, string? Subject, string Body, string Language, IDictionary<string, string>? Metadata = null);

public sealed record MessageAccepted(string MessageId);

public interface IMessageChannelProvider
{
    string Channel { get; }
    Task<IntegrationResult<MessageAccepted>> SendAsync(OutboundMessage message, IntegrationContext context, CancellationToken ct = default);
}

public interface ISmsProvider : IMessageChannelProvider { }
public interface IWhatsAppProvider : IMessageChannelProvider { }
public interface IEmailProvider : IMessageChannelProvider { }
public interface IPushNotificationProvider : IMessageChannelProvider { }

#endregion

#region Crash detection

public sealed record CrashDetectionCapability(
    string Platform,
    bool Supported,
    bool RequiresEntitlement,
    string Mechanism,
    string Limitations);

public sealed record CrashSignal(string DeviceId, DateTime DetectedAtUtc, double? Latitude, double? Longitude, string Source, double? Confidence);

/// <summary>
/// Abstraction for device-reported crash detection (e.g. Apple SafetyKit on entitled apps).
/// The demonstration uses a simulated signal generator only. No accelerometer heuristic is used or claimed.
/// </summary>
public interface ICrashDetectionProvider
{
    CrashDetectionCapability GetCapability(string platform);
    bool IsAcceptable(CrashSignal signal, out string? reason);
}

#endregion
