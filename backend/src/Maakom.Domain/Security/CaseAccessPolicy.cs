using Maakom.Cases;
using Maakom.Documents;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;

namespace Maakom.Security;

/// <summary>
/// Resource-level authorization for emergency cases. Applied to every query and every action, so a caller can never reach
/// another citizen's case, another insurer's case or another embassy's jurisdiction by changing an identifier.
/// Cases outside the caller's scope are reported as "not found" to avoid disclosing their existence.
/// </summary>
public class CaseAccessPolicy : ITransientDependency
{
    public IQueryable<EmergencyCase> Filter(IQueryable<EmergencyCase> query, ActorScope scope)
    {
        if (scope.SeesAllCases) return query;

        if (scope.IsCitizen)
        {
            var own = scope.CitizenId!.Value;
            var followed = scope.FollowedCitizenIds.ToList();
            return query.Where(c => c.CitizenId == own || (c.CitizenId != null && followed.Contains(c.CitizenId.Value)));
        }

        if (scope.IsInsurer)
        {
            var insurer = scope.InsuranceCompanyId!.Value;
            return query.Where(c => c.InsuranceCompanyId == insurer && c.ReferralStatus != InsuranceReferralStatus.NotReferred);
        }

        if (scope.IsAssistanceProvider)
        {
            var org = scope.OrganizationId!.Value;
            return query.Where(c => c.AssistanceProviderId == org);
        }

        if (scope.IsEmbassy)
        {
            var org = scope.OrganizationId!.Value;
            var countries = scope.JurisdictionCountries.ToList();
            return query.Where(c => countries.Contains(c.CountryCode) || c.ReportedByOrganizationId == org || c.EmbassyOrganizationId == org);
        }

        return query.Where(_ => false);
    }

    public bool CanView(EmergencyCase c, ActorScope scope)
    {
        if (scope.SeesAllCases) return true;
        if (scope.IsCitizen)
        {
            return c.CitizenId.HasValue && (c.CitizenId == scope.CitizenId || scope.FollowedCitizenIds.Contains(c.CitizenId.Value));
        }
        if (scope.IsInsurer)
        {
            return c.InsuranceCompanyId == scope.InsuranceCompanyId && c.ReferralStatus != InsuranceReferralStatus.NotReferred;
        }
        if (scope.IsAssistanceProvider) return c.AssistanceProviderId == scope.OrganizationId;
        if (scope.IsEmbassy)
        {
            return scope.JurisdictionCountries.Contains(c.CountryCode)
                   || c.ReportedByOrganizationId == scope.OrganizationId
                   || c.EmbassyOrganizationId == scope.OrganizationId;
        }
        return false;
    }

    /// <summary>Throws <see cref="EntityNotFoundException"/> when the case is outside the caller's scope.</summary>
    public void EnsureCanView(EmergencyCase c, ActorScope scope)
    {
        if (!CanView(c, scope)) throw new EntityNotFoundException(typeof(EmergencyCase), c.Id);
    }

    /// <summary>The citizen who owns the case is the only citizen allowed to act on it (followers are read-only).</summary>
    public bool IsCaseOwner(EmergencyCase c, ActorScope scope) => scope.IsCitizen && c.CitizenId == scope.CitizenId;

    /// <summary>Highest timeline/note visibility the caller may read.</summary>
    public CaseVisibility MaxVisibility(ActorScope scope)
    {
        if (scope.SeesAllCases) return CaseVisibility.Internal;
        if (scope.IsInsurer || scope.IsAssistanceProvider || scope.IsEmbassy) return CaseVisibility.Partner;
        return CaseVisibility.Citizen;
    }

    public bool CanSee(CaseVisibility itemVisibility, ActorScope scope) => (int)itemVisibility <= (int)MaxVisibility(scope);

    /// <summary>
    /// Medical documents are restricted: operations, clinical reviewers and oversight roles, the assigned insurer / assistance
    /// provider, and the patient who owns the case. Embassy officers and family followers have no access to medical documents.
    /// </summary>
    public bool CanDownload(Attachment attachment, EmergencyCase? c, ActorScope scope)
    {
        if (c is null)
        {
            return scope.SeesAllCases || (scope.IsCitizen && attachment.CitizenId == scope.CitizenId);
        }
        if (!CanView(c, scope)) return false;
        if (!CanSee(attachment.Visibility, scope)) return false;
        if (!attachment.IsMedical) return true;

        // Least privilege: system administrators and governance reviewers see aggregate data, not medical documents.
        if (scope.IsNationalOperations
            || scope.HasRole(MaakomRoles.ExceptionalCoverageApprover)
            || scope.HasRole(MaakomRoles.Auditor)) return true;
        if (scope.IsInsurer || scope.IsAssistanceProvider) return true;
        if (scope.IsCitizen) return IsCaseOwner(c, scope);
        return false;
    }
}
