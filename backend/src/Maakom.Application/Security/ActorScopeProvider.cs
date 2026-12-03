using Maakom.Citizens;
using Maakom.Insurance;
using Maakom.Organizations;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace Maakom.Security;

/// <summary>
/// Resolves the <see cref="ActorScope"/> of the current caller from the database (organisation membership, insurer,
/// embassy jurisdiction, citizen profile and family-follow grants). Computed once per request.
/// </summary>
public class ActorScopeProvider : IScopedDependency
{
    private readonly ICurrentUser _currentUser;
    private readonly IRepository<OrganizationMember, Guid> _members;
    private readonly IRepository<Organization, Guid> _organizations;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Jurisdiction, Guid> _jurisdictions;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<Dependent, Guid> _dependents;
    private ActorScope? _cached;
    private Organization? _organization;

    public ActorScopeProvider(
        ICurrentUser currentUser,
        IRepository<OrganizationMember, Guid> members,
        IRepository<Organization, Guid> organizations,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Jurisdiction, Guid> jurisdictions,
        IRepository<Citizen, Guid> citizens,
        IRepository<Dependent, Guid> dependents)
    {
        _currentUser = currentUser;
        _members = members;
        _organizations = organizations;
        _insurers = insurers;
        _jurisdictions = jurisdictions;
        _citizens = citizens;
        _dependents = dependents;
    }

    public Organization? Organization => _organization;

    public async Task<ActorScope> GetAsync()
    {
        if (_cached is not null) return _cached;
        if (!_currentUser.IsAuthenticated || _currentUser.Id is null)
        {
            return _cached = new ActorScope { Name = "anonymous" };
        }

        var userId = _currentUser.Id.Value;
        var roles = _currentUser.Roles.ToHashSet(StringComparer.Ordinal);
        var name = string.Join(" ", new[] { _currentUser.Name, _currentUser.SurName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (string.IsNullOrWhiteSpace(name)) name = _currentUser.UserName ?? userId.ToString();

        Guid? orgId = null;
        OrganizationType? orgType = null;
        Guid? insurerId = null;
        var countries = new List<string>();
        var member = await _members.FirstOrDefaultAsync(m => m.UserId == userId);
        if (member is not null)
        {
            _organization = await _organizations.FindAsync(member.OrganizationId);
            if (_organization is { IsActive: true })
            {
                orgId = _organization.Id;
                orgType = _organization.Type;
                if (orgType == OrganizationType.InsuranceCompany)
                {
                    insurerId = (await _insurers.FirstOrDefaultAsync(i => i.OrganizationId == orgId))?.Id;
                }
                if (orgType == OrganizationType.Embassy)
                {
                    countries = (await _jurisdictions.GetListAsync(j => j.OrganizationId == orgId)).Select(j => j.CountryCode).ToList();
                }
            }
        }

        Guid? citizenId = null;
        var followed = new List<Guid>();
        if (roles.Contains(MaakomRoles.Citizen))
        {
            var citizen = await _citizens.FirstOrDefaultAsync(c => c.UserId == userId);
            if (citizen is not null)
            {
                citizenId = citizen.Id;
                name = citizen.FullNameEn;
                followed = (await _dependents.GetListAsync(d => d.LinkedCitizenId == citizen.Id && d.CanFollowCases))
                    .Select(d => d.CitizenId).Distinct().ToList();
            }
        }

        _cached = new ActorScope
        {
            UserId = userId,
            Name = name,
            Roles = roles,
            OrganizationId = orgId,
            OrganizationType = orgType,
            InsuranceCompanyId = insurerId,
            JurisdictionCountries = countries,
            CitizenId = citizenId,
            FollowedCitizenIds = followed
        };
        return _cached;
    }
}
