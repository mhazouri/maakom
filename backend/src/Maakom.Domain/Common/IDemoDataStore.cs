namespace Maakom.Common;

/// <summary>Bulk removal of operational demonstration data (used only by the demo-only reset).</summary>
public interface IDemoDataStore
{
    Task TruncateOperationalDataAsync(CancellationToken ct = default);
}
