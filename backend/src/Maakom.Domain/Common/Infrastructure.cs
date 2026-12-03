using System.Text.Json;
using System.Text.Json.Serialization;
using Maakom.Audit;
using Maakom.Integration;
using Maakom.Security;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Tracing;

namespace Maakom.Common;

/// <summary>Per-request technical context (client address, correlation id). The host supplies the HTTP implementation.</summary>
public interface IRequestContext
{
    string? ClientIp { get; }
    string? CorrelationId { get; }
}

public class NullRequestContext : IRequestContext, ISingletonDependency
{
    private readonly ICorrelationIdProvider _correlation;
    public NullRequestContext(ICorrelationIdProvider correlation) => _correlation = correlation;
    public string? ClientIp => null;
    public string? CorrelationId => _correlation.Get();
}

/// <summary>Database sequences for human-readable references (case, GOP, exceptional request).</summary>
public interface IReferenceSequenceProvider
{
    Task<long> NextAsync(string sequenceName, CancellationToken ct = default);
}

public static class ReferenceSequences
{
    public const string Case = "case_reference_seq";
    public const string Gop = "gop_reference_seq";
    public const string Exceptional = "exceptional_reference_seq";
    public const string Certificate = "coverage_certificate_seq";
}

public class ReferenceGenerator : ITransientDependency
{
    private readonly IReferenceSequenceProvider _sequences;
    private readonly IClock _clock;

    public ReferenceGenerator(IReferenceSequenceProvider sequences, IClock clock)
    {
        _sequences = sequences;
        _clock = clock;
    }

    public async Task<string> NextCaseReferenceAsync() => $"MAK-{_clock.Now.Year}-{await _sequences.NextAsync(ReferenceSequences.Case):D6}";
    public async Task<string> NextGopReferenceAsync() => $"GOP-{_clock.Now.Year}-{await _sequences.NextAsync(ReferenceSequences.Gop):D5}";
    public async Task<string> NextExceptionalReferenceAsync() => $"EXC-{_clock.Now.Year}-{await _sequences.NextAsync(ReferenceSequences.Exceptional):D4}";
    public async Task<string> NextCertificateAsync() => $"MKC-{_clock.Now.Year}-{await _sequences.NextAsync(ReferenceSequences.Certificate):D7}";
}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

/// <summary>Writes integration side effects to the transactional outbox (same transaction as the business change).</summary>
public class OutboxWriter : ITransientDependency
{
    private readonly IRepository<OutboxMessage, Guid> _outbox;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly IRequestContext _request;

    public OutboxWriter(IRepository<OutboxMessage, Guid> outbox, IGuidGenerator guid, IClock clock, IRequestContext request)
    {
        _outbox = outbox;
        _guid = guid;
        _clock = clock;
        _request = request;
    }

    public async Task<Guid> EnqueueAsync<T>(string eventType, T payload, Guid? caseId = null, TimeSpan? delay = null)
    {
        var msg = new OutboxMessage(_guid.Create(), eventType, JsonSerializer.Serialize(payload, JsonDefaults.Options), _clock.Now, _request.CorrelationId, caseId);
        if (delay.HasValue) msg.NextAttemptAt = _clock.Now + delay.Value;
        await _outbox.InsertAsync(msg);
        return msg.Id;
    }
}

/// <summary>Business audit trail writer. Callers must pass redacted details only.</summary>
public class AuditTrail : ITransientDependency
{
    private readonly IRepository<AuditTrailEntry, Guid> _repo;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly IRequestContext _request;

    public AuditTrail(IRepository<AuditTrailEntry, Guid> repo, IGuidGenerator guid, IClock clock, IRequestContext request)
    {
        _repo = repo;
        _guid = guid;
        _clock = clock;
        _request = request;
    }

    public async Task LogAsync(ActorScope actor, string action, string entityType, object? entityId, Guid? caseId = null,
        string? details = null, string? reason = null, bool succeeded = true)
    {
        var entry = new AuditTrailEntry(_guid.Create(), _clock.Now, action, entityType, entityId?.ToString())
        {
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRoles = string.Join(",", actor.Roles),
            ActorOrganizationId = actor.OrganizationId,
            CaseId = caseId,
            Details = Truncate(details, 2000),
            Reason = Truncate(reason, 1000),
            ClientIp = _request.ClientIp,
            CorrelationId = _request.CorrelationId,
            Succeeded = succeeded
        };
        await _repo.InsertAsync(entry);
    }

    private static string? Truncate(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];
}

public static class Masking
{
    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return "";
        var digits = phone.Trim();
        return digits.Length <= 4 ? "••••" : $"{digits[..Math.Min(5, digits.Length - 3)]}•••{digits[^3..]}";
    }

    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "••••";
        var parts = email.Split('@');
        return $"{parts[0][..1]}•••@{parts[1]}";
    }

    public static string MaskNationalId(string? id) =>
        string.IsNullOrWhiteSpace(id) || id.Length < 4 ? "••••" : $"{id[..1]}•••••{id[^4..]}";
}
