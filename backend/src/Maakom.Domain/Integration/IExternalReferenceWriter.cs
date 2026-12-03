namespace Maakom.Integration;

/// <summary>
/// Records external references returned asynchronously by partner systems. Implemented as conditional column updates
/// (only when empty) that do not touch the aggregate's concurrency stamp, so background enrichment never conflicts with a
/// user who is editing the same case or GOP at that moment.
/// </summary>
public interface IExternalReferenceWriter
{
    Task SetCaseInsurerReferenceIfEmptyAsync(Guid caseId, string? reference, CancellationToken ct = default);
    Task SetCaseAssistanceReferenceIfEmptyAsync(Guid caseId, string? reference, CancellationToken ct = default);
    Task SetGopReferenceIfEmptyAsync(Guid gopId, string? reference, CancellationToken ct = default);
    Task SetAdmissionReferenceIfEmptyAsync(Guid caseId, Guid? hospitalId, string? reference, CancellationToken ct = default);
}
