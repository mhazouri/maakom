using Maakom.Cases;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Documents;

/// <summary>
/// Metadata of a stored file. Content lives in object storage (MinIO) under <see cref="StorageKey"/> and is only
/// served through the authorised download endpoint – never through public object URLs.
/// </summary>
public class Attachment : FullAuditedAggregateRoot<Guid>
{
    public Guid? CaseId { get; set; }
    public Guid? CitizenId { get; set; }
    public string FileName { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public long SizeBytes { get; set; }
    public string StorageKey { get; set; } = default!;
    public string Sha256 { get; set; } = default!;
    public AttachmentCategory Category { get; set; }
    /// <summary>Medical documents have restricted access (operations, clinical, assigned insurer, the patient).</summary>
    public bool IsMedical { get; set; }
    public CaseVisibility Visibility { get; set; }
    public Guid? UploadedByOrganizationId { get; set; }
    public string? UploadedByName { get; set; }
    public string? Description { get; set; }

    protected Attachment() { }

    public Attachment(Guid id, string fileName, string contentType, long size, string storageKey, string sha256, AttachmentCategory category) : base(id)
    {
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = size;
        StorageKey = storageKey;
        Sha256 = sha256;
        Category = category;
        IsMedical = category is AttachmentCategory.MedicalReport or AttachmentCategory.MedicalClearance;
    }
}
