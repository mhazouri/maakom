using Maakom.Integration;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;

namespace Maakom.EntityFrameworkCore;

public class EfExternalReferenceWriter : IExternalReferenceWriter, ITransientDependency
{
    private readonly IDbContextProvider<MaakomDbContext> _provider;
    public EfExternalReferenceWriter(IDbContextProvider<MaakomDbContext> provider) => _provider = provider;

    public async Task SetCaseInsurerReferenceIfEmptyAsync(Guid caseId, string? reference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reference)) return;
        var db = await _provider.GetDbContextAsync();
        await db.EmergencyCases.Where(c => c.Id == caseId && c.ExternalInsurerReference == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExternalInsurerReference, reference), ct);
    }

    public async Task SetCaseAssistanceReferenceIfEmptyAsync(Guid caseId, string? reference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reference)) return;
        var db = await _provider.GetDbContextAsync();
        await db.EmergencyCases.Where(c => c.Id == caseId && c.ExternalAssistanceReference == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExternalAssistanceReference, reference), ct);
    }

    public async Task SetGopReferenceIfEmptyAsync(Guid gopId, string? reference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reference)) return;
        var db = await _provider.GetDbContextAsync();
        await db.GuaranteesOfPayment.Where(g => g.Id == gopId && g.ExternalReference == null)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.ExternalReference, reference), ct);
    }

    public async Task SetAdmissionReferenceIfEmptyAsync(Guid caseId, Guid? hospitalId, string? reference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reference) || hospitalId is null) return;
        var db = await _provider.GetDbContextAsync();
        var latest = await db.HospitalAdmissions.Where(a => a.CaseId == caseId && a.HospitalId == hospitalId)
            .OrderByDescending(a => a.CreationTime).Select(a => a.Id).FirstOrDefaultAsync(ct);
        if (latest == Guid.Empty) return;
        await db.HospitalAdmissions.Where(a => a.Id == latest && a.ExternalReference == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ExternalReference, reference), ct);
    }
}
