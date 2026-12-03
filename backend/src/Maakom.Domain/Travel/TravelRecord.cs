using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Travel;

public class TravelRecord : FullAuditedAggregateRoot<Guid>
{
    public Guid CitizenId { get; set; }
    public string? TravelReference { get; set; }
    public string DestinationCountryCode { get; set; } = default!;
    public string? DestinationCity { get; set; }
    public DateTime DepartedAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public DateTime? PlannedReturnDate { get; set; }
    public TravelRecordStatus Status { get; set; }
    public TravelRecordSource Source { get; set; }
    public Guid? DepartureEventId { get; set; }
    public Guid? ArrivalEventId { get; set; }
    public string? Notes { get; set; }

    protected TravelRecord() { }

    public TravelRecord(Guid id, Guid citizenId, string destination, DateTime departedAt, TravelRecordSource source) : base(id)
    {
        CitizenId = citizenId;
        DestinationCountryCode = destination;
        DepartedAt = departedAt;
        Source = source;
        Status = TravelRecordStatus.Abroad;
    }

    public void MarkReturned(DateTime returnedAt, Guid? arrivalEventId)
    {
        ReturnedAt = returnedAt;
        ArrivalEventId = arrivalEventId;
        Status = TravelRecordStatus.Returned;
    }
}

/// <summary>Raw border crossing event received from the (simulated) border control integration. Deduplicated by <see cref="ExternalEventId"/>.</summary>
public class BorderCrossingEvent : Entity<Guid>
{
    public string ExternalEventId { get; set; } = default!;
    public string NationalId { get; set; } = default!;
    public Guid? CitizenId { get; set; }
    public BorderCrossingDirection Direction { get; set; }
    public DateTime OccurredAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string CountryCode { get; set; } = default!;
    public string? PortOfEntry { get; set; }
    public string? TravelReference { get; set; }
    public BorderEventProcessingStatus Status { get; set; }
    public string? ProcessingNotes { get; set; }
    public Guid? TravelRecordId { get; set; }
    public string? CorrelationId { get; set; }

    protected BorderCrossingEvent() { }

    public BorderCrossingEvent(Guid id, string externalEventId, string nationalId, BorderCrossingDirection direction,
        DateTime occurredAt, DateTime receivedAt, string countryCode) : base(id)
    {
        ExternalEventId = externalEventId;
        NationalId = nationalId;
        Direction = direction;
        OccurredAt = occurredAt;
        ReceivedAt = receivedAt;
        CountryCode = countryCode;
        Status = BorderEventProcessingStatus.Received;
    }
}
