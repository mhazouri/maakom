using System.Text;
using System.Text.Json;
using Maakom.Common;
using Maakom.Integration;
using Maakom.Integrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.Controllers;

/// <summary>
/// Inbound webhooks from external (simulated) systems. Authentication is by HMAC-SHA256 signature with a timestamp
/// tolerance (replay protection); processing is exactly-once through the inbox.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[EnableRateLimiting("webhook")]
[Route("api/integrations/webhooks")]
[ApiExplorerSettings(GroupName = "v1")]
public class IntegrationWebhookController : AbpControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    private readonly InboundIntegrationService _inbound;
    private readonly IRepository<IntegrationEvent, Guid> _log;
    private readonly IUnitOfWorkManager _uow;
    private readonly MaakomOptions _options;

    public IntegrationWebhookController(InboundIntegrationService inbound, IRepository<IntegrationEvent, Guid> log, IUnitOfWorkManager uow, IOptions<MaakomOptions> options)
    {
        _inbound = inbound;
        _log = log;
        _uow = uow;
        _options = options.Value;
    }

    [HttpPost("border-control")]
    public async Task<IActionResult> BorderControlAsync() =>
        await HandleAsync("border-control", body => _inbound.ProcessBorderEventAsync(JsonSerializer.Deserialize<BorderCrossingNotification>(body, Json)!));

    [HttpPost("insurers/{code}")]
    public async Task<IActionResult> InsurerAsync(string code) =>
        await HandleAsync($"insurer:{code}", body => _inbound.ProcessInsurerEventAsync(code, Parse(body)));

    [HttpPost("hospitals/{code}")]
    public async Task<IActionResult> HospitalAsync(string code) =>
        await HandleAsync($"hospital:{code}", body => _inbound.ProcessHospitalEventAsync(code, Parse(body)));

    [HttpPost("evacuation/{code}")]
    public async Task<IActionResult> EvacuationAsync(string code) =>
        await HandleAsync($"evacuation:{code}", body => _inbound.ProcessEvacuationEventAsync(code, Parse(body)));

    [HttpPost("gateways/{channel}")]
    public async Task<IActionResult> GatewayAsync(string channel) =>
        await HandleAsync($"gateway:{channel}", body => _inbound.ProcessGatewayReceiptAsync(channel, Parse(body)));

    private static WebhookEventDto Parse(string body) => JsonSerializer.Deserialize<WebhookEventDto>(body, Json)
                                                         ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Empty payload");

    private async Task<IActionResult> HandleAsync(string source, Func<string, Task<InboundResult>> process)
    {
        Request.EnableBuffering();
        string body;
        using (var reader = new StreamReader(Request.Body, Encoding.UTF8, leaveOpen: true)) body = await reader.ReadToEndAsync();

        var secret = _options.WebhookSecret;
        string? failure = null;
        if (string.IsNullOrWhiteSpace(secret) ||
            !WebhookSignature.Verify(secret, body, Request.Headers[WebhookSignature.HeaderName], DateTimeOffset.UtcNow, TimeSpan.FromSeconds(_options.WebhookToleranceSeconds), out failure))
        {
            using var audit = _uow.Begin(requiresNew: true);
            await _log.InsertAsync(new IntegrationEvent(LazyServiceProvider.LazyGetRequiredService<IGuidGenerator>().Create(), source, IntegrationDirection.Inbound,
                "webhook", LazyServiceProvider.LazyGetRequiredService<IClock>().Now)
            {
                Status = IntegrationEventStatus.Rejected, Error = $"Signature rejected: {failure ?? "webhook secret not configured"}", HttpStatus = 401
            });
            await audit.CompleteAsync();
            return Unauthorized(new { error = "invalid signature" });
        }

        try
        {
            using var uow = _uow.Begin(requiresNew: true, isTransactional: true);
            var result = await process(body);
            await uow.CompleteAsync();
            return Ok(new { status = result.Outcome, duplicate = result.Duplicate });
        }
        catch (Exception ex) when (Cases.CaseIntakeService.IsUniqueViolation(ex))
        {
            // Concurrent redelivery of the same event: the inbox unique index guarantees a single effect.
            return Ok(new { status = "duplicate", duplicate = true });
        }
    }
}
