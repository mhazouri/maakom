using Microsoft.AspNetCore.Authorization;
using Maakom.Cases;
using Maakom.Common;
using Maakom.Localization;
using Maakom.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom;

/// <summary>Base class: resolves the caller's scope and loads cases through the resource-level access policy.</summary>
public abstract class MaakomAppService : ApplicationService
{
    protected MaakomAppService()
    {
        LocalizationResource = typeof(MaakomResource);
    }

    protected ActorScopeProvider ActorProvider => LazyServiceProvider.LazyGetRequiredService<ActorScopeProvider>();
    protected CaseAccessPolicy AccessPolicy => LazyServiceProvider.LazyGetRequiredService<CaseAccessPolicy>();
    protected IRepository<EmergencyCase, Guid> CaseRepository => LazyServiceProvider.LazyGetRequiredService<IRepository<EmergencyCase, Guid>>();
    protected CaseWorkflowManager Workflow => LazyServiceProvider.LazyGetRequiredService<CaseWorkflowManager>();
    protected AuditTrail Audit => LazyServiceProvider.LazyGetRequiredService<AuditTrail>();
    protected MaakomOptions Options => LazyServiceProvider.LazyGetRequiredService<IOptions<MaakomOptions>>().Value;

    protected Task<ActorScope> GetActorAsync() => ActorProvider.GetAsync();

    /// <summary>Loads a case the caller may view; otherwise reports "not found" (no existence disclosure).</summary>
    protected async Task<(EmergencyCase Case, ActorScope Actor)> GetVisibleCaseAsync(Guid caseId)
    {
        var actor = await GetActorAsync();
        var c = await CaseRepository.FindAsync(caseId) ?? throw new EntityNotFoundException(typeof(EmergencyCase), caseId);
        AccessPolicy.EnsureCanView(c, actor);
        return (c, actor);
    }

    /// <summary>Requires the permission and that the case is in the caller's scope.</summary>
    protected async Task<(EmergencyCase Case, ActorScope Actor)> GetCaseForActionAsync(Guid caseId, string permission)
    {
        await AuthorizationService.CheckAsync(permission);
        return await GetVisibleCaseAsync(caseId);
    }

    protected static void Require(bool condition, string message)
    {
        if (!condition) throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", message);
    }

    protected static void Forbid(string? detail = null) =>
        throw new AbpAuthorizationException(detail ?? "You are not authorised to perform this action on this case.", MaakomErrorCodes.NotAuthorizedForCase);

    protected void EnsureDemoMode()
    {
        if (!Options.DemoMode) throw new BusinessException(MaakomErrorCodes.DemoModeOnly);
    }
}
