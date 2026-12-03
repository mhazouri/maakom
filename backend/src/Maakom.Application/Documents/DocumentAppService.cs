using Volo.Abp.Uow;
using Volo.Abp.Settings;
using System.Security.Cryptography;
using Maakom.Cases;
using Maakom.Permissions;
using Maakom.Settings;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.BlobStoring;
using Volo.Abp.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Documents;

public class UploadDocumentInput
{
    public IRemoteStreamContent File { get; set; } = default!;
    public AttachmentCategory Category { get; set; } = AttachmentCategory.Supporting;
    public CaseVisibility Visibility { get; set; } = CaseVisibility.Partner;
    public string? Description { get; set; }
}

/// <summary>
/// Case documents and media. Uploads are validated (allow-list of types, magic-number sniffing, size limit, safe file names)
/// and stored in object storage; downloads are only served through this authorised endpoint, with medical-document restrictions.
/// </summary>
[Authorize]
public class DocumentAppService : MaakomAppService
{
    private static readonly Dictionary<string, string[]> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"] = [".pdf"],
        ["image/jpeg"] = [".jpg", ".jpeg"],
        ["image/png"] = [".png"],
        ["image/webp"] = [".webp"],
        ["image/heic"] = [".heic"],
        ["audio/webm"] = [".webm", ".weba"],
        ["audio/ogg"] = [".ogg", ".oga"],
        ["audio/mp4"] = [".m4a", ".mp4"],
        ["audio/aac"] = [".aac", ".m4a"],
        ["audio/mpeg"] = [".mp3"],
        ["audio/wav"] = [".wav"],
        ["audio/x-wav"] = [".wav"],
        ["video/webm"] = [".webm"]
    };

    private readonly IRepository<Attachment, Guid> _attachments;
    private readonly IBlobContainer<MaakomDocumentsContainer> _blobs;

    public DocumentAppService(IRepository<Attachment, Guid> attachments, IBlobContainer<MaakomDocumentsContainer> blobs)
    {
        _attachments = attachments;
        _blobs = blobs;
    }

    [Authorize(MaakomPermissions.Documents.Upload)]
    public async Task<AttachmentDto> UploadAsync(Guid id, UploadDocumentInput input)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var isOwner = AccessPolicy.IsCaseOwner(c, actor);
        if (actor.IsCitizen && !isOwner) Forbid("Family followers cannot upload documents.");
        if (actor.HasRole(MaakomRoles.Auditor) || actor.HasRole(MaakomRoles.GovernanceReviewer)) Forbid("Oversight roles are read-only.");
        var visibility = input.Visibility;
        if (actor.IsCitizen) visibility = CaseVisibility.Citizen;
        if (visibility == CaseVisibility.Internal && !actor.SeesAllCases) visibility = CaseVisibility.Partner;

        var maxMb = await SettingProvider.GetAsync(MaakomSettingNames.AttachmentMaxSizeMb, 10);
        var attachment = await StoreAsync(input.File, input.Category, visibility, input.Description, c, actor.OrganizationId, actor.Name, maxMb);

        await Workflow.AddTimelineAsync(c, TimelineCatalog.DocumentUploaded, visibility == CaseVisibility.Internal ? CaseVisibility.Internal : CaseVisibility.Partner,
            actor, $"{attachment.FileName} ({attachment.Category})");
        await Audit.LogAsync(actor, "Document.Uploaded", nameof(Attachment), attachment.Id, c.Id, $"category={attachment.Category}; size={attachment.SizeBytes}; medical={attachment.IsMedical}");
        await Workflow.PublishChangedAsync(c, "DocumentUploaded", CaseVisibility.Partner);
        return CaseViewBuilder.MapAttachment(attachment);
    }

    /// <summary>Validates and stores a file. Used by uploads, voice messages and chat attachments.</summary>
    [RemoteService(false)]
    public async Task<Attachment> StoreAsync(IRemoteStreamContent file, AttachmentCategory category, CaseVisibility visibility, string? description,
        EmergencyCase c, Guid? organizationId, string uploaderName, int maxMb)
    {
        if (file is null) Reject("no file supplied");
        var contentType = (file!.ContentType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (!AllowedTypes.TryGetValue(contentType, out var extensions)) Reject($"content type '{contentType}' is not allowed");

        var safeName = SanitizeFileName(file.FileName ?? "upload");
        var ext = Path.GetExtension(safeName).ToLowerInvariant();
        if (!extensions!.Contains(ext)) safeName = Path.ChangeExtension(safeName, extensions[0]);

        var maxBytes = (long)maxMb * 1024 * 1024;
        using var buffer = new MemoryStream();
        var stream = file.GetStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > maxBytes) Reject($"file exceeds the {maxMb} MB limit");
        }
        if (buffer.Length == 0) Reject("the file is empty");
        var bytes = buffer.ToArray();
        if (!MatchesSignature(contentType, bytes)) Reject("file content does not match its declared type");

        var id = GuidGenerator.Create();
        var key = $"cases/{c.Id}/{id}{Path.GetExtension(safeName)}";
        await _blobs.SaveAsync(key, bytes, overrideExisting: false);
        var attachment = new Attachment(id, safeName, contentType, bytes.Length, key, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), category)
        {
            CaseId = c.Id,
            CitizenId = c.CitizenId,
            Visibility = visibility,
            UploadedByOrganizationId = organizationId,
            UploadedByName = uploaderName,
            Description = description
        };
        await _attachments.InsertAsync(attachment, autoSave: true);
        return attachment;
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<List<AttachmentDto>> GetListAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var all = await _attachments.GetListAsync(a => a.CaseId == c.Id);
        return all.Where(a => AccessPolicy.CanSee(a.Visibility, actor))
            .Where(a => !actor.IsEmbassy || !a.IsMedical)
            .Where(a => !(actor.IsEmbassy && a.Category == AttachmentCategory.GuaranteeOfPayment))
            .Where(a => !(actor.IsCitizen && !AccessPolicy.IsCaseOwner(c, actor) && a.IsMedical))
            .OrderByDescending(a => a.CreationTime)
            .Select(CaseViewBuilder.MapAttachment).ToList();
    }

    /// <summary>Protected download. Authorization is re-evaluated on every request (no public object URLs).</summary>
    [Authorize]
    public async Task<IRemoteStreamContent> GetDownloadAsync(Guid id)
    {
        var actor = await GetActorAsync();
        var attachment = await _attachments.FindAsync(id) ?? throw new EntityNotFoundException(typeof(Attachment), id);
        EmergencyCase? c = attachment.CaseId.HasValue ? await CaseRepository.FindAsync(attachment.CaseId.Value) : null;
        if (c is not null && !AccessPolicy.CanView(c, actor)) throw new EntityNotFoundException(typeof(Attachment), id);
        if (!AccessPolicy.CanDownload(attachment, c, actor) || actor.IsEmbassy && attachment.Category == AttachmentCategory.GuaranteeOfPayment)
        {
            // Denied attempts are audited in their own transaction so the record survives the rejected request.
            using (var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
            {
                await Audit.LogAsync(actor, "Document.DownloadDenied", nameof(Attachment), attachment.Id, c?.Id, $"medical={attachment.IsMedical}", succeeded: false);
                await uow.CompleteAsync();
            }
            Forbid("You are not authorised to download this document.");
        }
        var bytes = await _blobs.GetAllBytesOrNullAsync(attachment.StorageKey) ?? throw new EntityNotFoundException(typeof(Attachment), id);
        await Audit.LogAsync(actor, "Document.Downloaded", nameof(Attachment), attachment.Id, c?.Id, $"medical={attachment.IsMedical}");
        return new RemoteStreamContent(new MemoryStream(bytes), attachment.FileName, attachment.ContentType);
    }

    private static void Reject(string reason) =>
        throw new BusinessException(MaakomErrorCodes.FileRejected).WithData("reason", reason);

    public static string SanitizeFileName(string name)
    {
        var file = Path.GetFileName(name.Replace('\\', '/'));
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', '"', '\'', '`', '%', ';']).ToHashSet();
        var cleaned = new string(file.Where(ch => !invalid.Contains(ch) && !char.IsControl(ch)).ToArray()).Trim('.', ' ');
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = "upload";
        return cleaned.Length > 120 ? cleaned[^120..] : cleaned;
    }

    /// <summary>Magic-number validation so a renamed executable or script cannot be stored as a "PDF" or "image".</summary>
    public static bool MatchesSignature(string contentType, byte[] b)
    {
        bool StartsWith(params byte[] sig) => b.Length >= sig.Length && sig.Select((x, i) => b[i] == x).All(x => x);
        bool At(int offset, string ascii) => b.Length >= offset + ascii.Length && System.Text.Encoding.ASCII.GetString(b, offset, ascii.Length) == ascii;
        return contentType switch
        {
            "application/pdf" => At(0, "%PDF-"),
            "image/jpeg" => StartsWith(0xFF, 0xD8, 0xFF),
            "image/png" => StartsWith(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            "image/webp" => At(0, "RIFF") && At(8, "WEBP"),
            "image/heic" => At(4, "ftyp"),
            "audio/webm" or "video/webm" => StartsWith(0x1A, 0x45, 0xDF, 0xA3),
            "audio/ogg" => At(0, "OggS"),
            "audio/mp4" or "audio/aac" => At(4, "ftyp") || StartsWith(0xFF, 0xF1) || StartsWith(0xFF, 0xF9),
            "audio/mpeg" => At(0, "ID3") || StartsWith(0xFF, 0xFB) || StartsWith(0xFF, 0xF3) || StartsWith(0xFF, 0xF2),
            "audio/wav" or "audio/x-wav" => At(0, "RIFF") && At(8, "WAVE"),
            _ => false
        };
    }
}
