using Maakom.Organizations;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Identity;

namespace Maakom.Citizens;

/// <summary>Who am I: identity, roles, organisation/jurisdiction scope and granted permissions (drives the portal workspaces).</summary>
[Authorize]
public class MeAppService : MaakomAppService
{
    private readonly IPermissionDefinitionManager _definitions;
    private readonly IIdentityUserRepository _users;

    public MeAppService(IPermissionDefinitionManager definitions, IIdentityUserRepository users)
    {
        _definitions = definitions;
        _users = users;
    }

    public async Task<MeDto> GetAsync()
    {
        var actor = await GetActorAsync();
        var org = ActorProvider.Organization;
        var user = await _users.GetAsync(actor.UserId!.Value);
        var granted = new List<string>();
        foreach (var p in await _definitions.GetPermissionsAsync())
        {
            if (p.Name.StartsWith("Maakom.") && await AuthorizationService.IsGrantedAsync(p.Name)) granted.Add(p.Name);
        }

        var workspace = actor.Roles switch
        {
            var r when r.Contains(MaakomRoles.Citizen) => "citizen",
            var r when r.Contains(MaakomRoles.SystemAdministrator) => "admin",
            var r when r.Contains(MaakomRoles.InsuranceOfficer) || r.Contains(MaakomRoles.InsuranceSupervisor) || r.Contains(MaakomRoles.InternationalAssistanceOfficer) => "insurance",
            var r when r.Contains(MaakomRoles.EmbassyOfficer) => "embassy",
            var r when r.Contains(MaakomRoles.MedicalEvacuationCoordinator) || r.Contains(MaakomRoles.MedicalReviewer) => "evacuation",
            var r when r.Contains(MaakomRoles.GovernanceReviewer) || r.Contains(MaakomRoles.ExceptionalCoverageApprover) || r.Contains(MaakomRoles.Auditor) => "governance",
            _ => "operations"
        };

        return new MeDto
        {
            UserId = user.Id,
            UserName = user.UserName,
            Name = actor.Name,
            Email = user.Email,
            Roles = actor.Roles.OrderBy(r => r).ToList(),
            GrantedPermissions = granted,
            OrganizationId = org?.Id,
            OrganizationNameEn = org?.NameEn,
            OrganizationNameAr = org?.NameAr,
            OrganizationType = org?.Type.ToString(),
            InsuranceCompanyId = actor.InsuranceCompanyId,
            JurisdictionCountries = actor.JurisdictionCountries.ToList(),
            CitizenId = actor.CitizenId,
            PrimaryWorkspace = workspace,
            DemoMode = Options.DemoMode
        };
    }
}
