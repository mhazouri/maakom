using Maakom.Organizations;

namespace Maakom.Security;

/// <summary>
/// Everything the backend needs to decide what a caller may see and do: identity, roles, organisation, jurisdiction and
/// (for citizens) the citizen profile plus the family members who explicitly allowed them to follow their cases.
/// Built per request from the database – never from client-supplied values.
/// </summary>
public sealed class ActorScope
{
    public static readonly ActorScope System = new()
    {
        UserId = null,
        Name = "MA'AKOM Platform",
        Roles = new HashSet<string>(),
        IsSystem = true
    };

    public Guid? UserId { get; init; }
    public string Name { get; init; } = "";
    public IReadOnlySet<string> Roles { get; init; } = new HashSet<string>();
    public Guid? OrganizationId { get; init; }
    public OrganizationType? OrganizationType { get; init; }
    public Guid? InsuranceCompanyId { get; init; }
    public IReadOnlyCollection<string> JurisdictionCountries { get; init; } = Array.Empty<string>();
    public Guid? CitizenId { get; init; }
    public IReadOnlyCollection<Guid> FollowedCitizenIds { get; init; } = Array.Empty<Guid>();
    public bool IsSystem { get; init; }

    public bool HasRole(string role) => Roles.Contains(role);

    public bool IsNationalOperations => IsSystem || MaakomRoles.NationalOperations.Any(Roles.Contains);
    public bool IsOversight => MaakomRoles.Oversight.Any(Roles.Contains);
    public bool SeesAllCases => IsNationalOperations || IsOversight;
    public bool IsCitizen => Roles.Contains(MaakomRoles.Citizen) && CitizenId.HasValue;
    public bool IsInsurer => (Roles.Contains(MaakomRoles.InsuranceOfficer) || Roles.Contains(MaakomRoles.InsuranceSupervisor)) && InsuranceCompanyId.HasValue;
    public bool IsAssistanceProvider => Roles.Contains(MaakomRoles.InternationalAssistanceOfficer) && OrganizationId.HasValue;
    public bool IsEmbassy => Roles.Contains(MaakomRoles.EmbassyOfficer) && OrganizationId.HasValue;
    public bool IsMedicalReviewer => Roles.Contains(MaakomRoles.MedicalReviewer);
}
