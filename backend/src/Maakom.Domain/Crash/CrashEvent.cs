using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Crash;

/// <summary>
/// A (simulated) crash detection signal awaiting the citizen's confirmation. A confirmed event creates an emergency case;
/// a cancelled event never does. Real automatic crash detection is an experimental capability outside the MVP.
/// </summary>
public class CrashEvent : CreationAuditedAggregateRoot<Guid>
{
    public Guid CitizenId { get; private set; }
    public string DeviceId { get; private set; } = default!;
    public string Source { get; private set; } = default!;
    public DateTime DetectedAt { get; private set; }
    public DateTime ConfirmationDeadline { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public string? CountryCode { get; private set; }
    public CrashEventStatus Status { get; private set; }
    public DateTime? RespondedAt { get; private set; }
    public Guid? CaseId { get; private set; }
    public bool IsSimulated { get; private set; }

    protected CrashEvent() { }

    public CrashEvent(Guid id, Guid citizenId, string deviceId, string source, DateTime detectedAt, DateTime deadline,
        double? lat, double? lng, string? countryCode, bool simulated) : base(id)
    {
        CitizenId = citizenId;
        DeviceId = deviceId;
        Source = source;
        DetectedAt = detectedAt;
        ConfirmationDeadline = deadline;
        Latitude = lat;
        Longitude = lng;
        CountryCode = countryCode;
        IsSimulated = simulated;
        Status = CrashEventStatus.PendingConfirmation;
    }

    public void Confirm(Guid caseId, DateTime at)
    {
        EnsurePending();
        Status = CrashEventStatus.Confirmed;
        RespondedAt = at;
        CaseId = caseId;
    }

    public void Cancel(DateTime at)
    {
        EnsurePending();
        Status = CrashEventStatus.Cancelled;
        RespondedAt = at;
    }

    public void TimeOut(Guid? caseId, DateTime at)
    {
        EnsurePending();
        Status = CrashEventStatus.TimedOut;
        RespondedAt = at;
        CaseId = caseId;
    }

    private void EnsurePending()
    {
        if (Status != CrashEventStatus.PendingConfirmation)
        {
            throw new BusinessException(MaakomErrorCodes.InvalidTransition)
                .WithData("machine", "CrashEvent").WithData("from", Status.ToString()).WithData("to", "responded");
        }
    }
}
