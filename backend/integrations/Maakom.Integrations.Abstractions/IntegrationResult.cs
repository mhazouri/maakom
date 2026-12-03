namespace Maakom.Integrations;

public enum IntegrationOutcome
{
    /// <summary>The external system accepted the request (it may still respond asynchronously by webhook).</summary>
    Success = 0,
    /// <summary>The external system processed the request and refused it for a business reason.</summary>
    Rejected = 1,
    /// <summary>Transient failure (timeout, 5xx, throttling). Safe to retry with the same idempotency key.</summary>
    TemporaryFailure = 2,
    /// <summary>Non-retryable failure (invalid request, unknown counterparty). Requires operator attention.</summary>
    PermanentFailure = 3
}

public sealed record IntegrationResult<T>(
    IntegrationOutcome Outcome,
    T? Value = default,
    string? ExternalReference = null,
    string? Error = null,
    int? HttpStatus = null,
    long ElapsedMilliseconds = 0)
{
    public bool IsSuccess => Outcome == IntegrationOutcome.Success;
    public bool IsRetryable => Outcome == IntegrationOutcome.TemporaryFailure;

    public static IntegrationResult<T> Ok(T value, string? externalReference = null, long elapsed = 0) =>
        new(IntegrationOutcome.Success, value, externalReference, null, 200, elapsed);

    public static IntegrationResult<T> Fail(IntegrationOutcome outcome, string error, int? status = null, long elapsed = 0) =>
        new(outcome, default, null, error, status, elapsed);
}

/// <summary>Common metadata every outbound integration call carries.</summary>
public sealed record IntegrationContext(string IdempotencyKey, string CorrelationId);
