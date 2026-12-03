using Maakom.Common;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;

namespace Maakom.EntityFrameworkCore;

public class EfDemoDataStore : IDemoDataStore, ITransientDependency
{
    // Operational tables only – reference data, organisations, users, roles, permissions and settings are preserved.
    private static readonly string[] Tables =
    [
        "MkMessages", "MkConversations", "MkCaseTimelineEvents", "MkStateTransitions", "MkCaseAssignments", "MkCaseLocations", "MkCaseNotes",
        "MkConsularAssistance", "MkHospitalAdmissions", "MkGuaranteesOfPayment", "MkEvacuationSegments", "MkMedicalClearances", "MkMedicalEvacuations",
        "MkSlaInstances", "MkEscalations", "MkExceptionalCoverageRequests", "MkAttachments", "MkEmergencyCases", "MkNotifications",
        "MkNotificationDeliveries", "MkOutboxMessages", "MkInboxMessages", "MkIntegrationEvents", "MkAuditTrail", "MkCrashEvents",
        "MkBorderCrossingEvents", "MkCitizenCoverages", "MkTravelRecords", "MkCitizenDevices", "MkDependents", "MkEmergencyContacts", "MkCitizens"
    ];

    private readonly IDbContextProvider<MaakomDbContext> _provider;

    public EfDemoDataStore(IDbContextProvider<MaakomDbContext> provider) => _provider = provider;

    public async Task TruncateOperationalDataAsync(CancellationToken ct = default)
    {
        var db = await _provider.GetDbContextAsync();
        // Table names are compile-time constants (no user input).
        var sql = "TRUNCATE TABLE " + string.Join(", ", Tables.Select(t => $"\"{t}\"")) + " CASCADE;";
        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}
