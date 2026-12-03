using Microsoft.AspNetCore.Identity;
using Volo.Abp.Authorization.Permissions;
using Maakom.Organizations;
using Maakom.Permissions;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;

namespace Maakom.Data;

public sealed record DemoAccount(string UserName, string Name, string Role, string? OrgCode, string Description, string? License = null);

/// <summary>Seeds roles, the least-privilege permission grants and one demonstration account per role.</summary>
public class IdentitySeeder : ITransientDependency
{
    public static readonly DemoAccount[] StaffAccounts =
    [
        new("ops.officer", "Reem Al-Otaibi", MaakomRoles.OperationsOfficer, ReferenceDataSeeder.Codes.Noc, "National Operations Centre case officer"),
        new("ops.officer2", "Turki Al-Shehri", MaakomRoles.OperationsOfficer, ReferenceDataSeeder.Codes.Noc, "Second operations officer (reassignment)"),
        new("ops.supervisor", "Hessa Al-Dossary", MaakomRoles.OperationsSupervisor, ReferenceDataSeeder.Codes.Noc, "Operations supervisor – escalations, reopen"),
        new("evac.coordinator", "Nawaf Al-Mutairi", MaakomRoles.MedicalEvacuationCoordinator, ReferenceDataSeeder.Codes.Noc, "Medical evacuation coordinator"),
        new("medical.reviewer", "Dr. Lama Al-Zahrani", MaakomRoles.MedicalReviewer, ReferenceDataSeeder.Codes.Noc, "Authorised clinical reviewer (fit-to-fly)", "DEMO-MD-0042"),
        new("insurer.gsi", "Omar Al-Rashid", MaakomRoles.InsuranceOfficer, ReferenceDataSeeder.Codes.Gsi, "Gulf Shield Insurance (fictional) – claims officer"),
        new("insurer.gsi.supervisor", "Mona Al-Saud", MaakomRoles.InsuranceSupervisor, ReferenceDataSeeder.Codes.Gsi, "Gulf Shield Insurance (fictional) – supervisor"),
        new("insurer.nca", "Yasser Al-Ghamdi", MaakomRoles.InsuranceOfficer, ReferenceDataSeeder.Codes.Nca, "Najd Care Assurance (fictional) – claims officer"),
        new("insurer.rst", "Dana Al-Harthy", MaakomRoles.InsuranceOfficer, ReferenceDataSeeder.Codes.Rst, "Red Sea Takaful (fictional) – claims officer"),
        new("assistance.gap", "Claire Martin", MaakomRoles.InternationalAssistanceOfficer, ReferenceDataSeeder.Codes.Gap, "Global Assist Partners (fictional) – coordinator"),
        new("embassy.paris", "Abdulaziz Al-Qahtani", MaakomRoles.EmbassyOfficer, "EMB-FR", "Embassy officer – Paris (FR, MC)"),
        new("embassy.london", "Sultan Al-Anazi", MaakomRoles.EmbassyOfficer, "EMB-GB", "Embassy officer – London (GB, IE)"),
        new("embassy.ankara", "Majed Al-Juhani", MaakomRoles.EmbassyOfficer, "EMB-TR", "Embassy officer – Ankara (TR)"),
        new("governance", "Nora Al-Faisal", MaakomRoles.GovernanceReviewer, ReferenceDataSeeder.Codes.Governance, "Governance reviewer – dashboards and reports"),
        new("exceptional.approver", "Khalid Al-Shammari", MaakomRoles.ExceptionalCoverageApprover, ReferenceDataSeeder.Codes.Governance, "Exceptional coverage approver"),
        new("auditor", "Amal Al-Subaie", MaakomRoles.Auditor, ReferenceDataSeeder.Codes.Governance, "Auditor – read-only audit trail"),
        new("sysadmin", "Platform Administrator", MaakomRoles.SystemAdministrator, ReferenceDataSeeder.Codes.PlatformAdmin, "System administrator and integration simulator")
    ];

    private readonly IdentityUserManager _users;
    private readonly IdentityRoleManager _roles;
    private readonly IIdentityUserRepository _userRepo;
    private readonly IPermissionDataSeeder _permissions;
    private readonly IPermissionGrantRepository _grants;
    private readonly IRepository<Organization, Guid> _orgs;
    private readonly IRepository<OrganizationMember, Guid> _members;
    private readonly IGuidGenerator _guid;
    private readonly MaakomOptions _options;

    public IdentitySeeder(IdentityUserManager users, IdentityRoleManager roles, IIdentityUserRepository userRepo, IPermissionDataSeeder permissions,
        IPermissionGrantRepository grants, IRepository<Organization, Guid> orgs, IRepository<OrganizationMember, Guid> members, IGuidGenerator guid,
        IOptions<MaakomOptions> options)
    {
        _users = users;
        _roles = roles;
        _userRepo = userRepo;
        _permissions = permissions;
        _grants = grants;
        _orgs = orgs;
        _members = members;
        _guid = guid;
        _options = options.Value;
    }

    public string DemoPassword => string.IsNullOrWhiteSpace(_options.DemoPassword) ? "Maakom#Demo2026" : _options.DemoPassword!;

    public async Task SeedRolesAndPermissionsAsync()
    {
        foreach (var role in MaakomRoles.All)
        {
            if (await _roles.FindByNameAsync(role) is null)
            {
                (await _roles.CreateAsync(new Volo.Abp.Identity.IdentityRole(_guid.Create(), role) { IsPublic = true })).CheckErrors();
            }
            // Re-sync grants to the matrix (removes stale grants, adds missing ones).
            var desired = MaakomPermissionMatrix.RolePermissions[role].ToHashSet();
            var existing = await _grants.GetListAsync(RolePermissionValueProvider.ProviderName, role);
            foreach (var stale in existing.Where(g => g.Name.StartsWith("Maakom.") && !desired.Contains(g.Name)))
            {
                await _grants.DeleteAsync(stale);
            }
            await _permissions.SeedAsync(RolePermissionValueProvider.ProviderName, role, desired);
        }
    }

    public async Task SeedStaffAsync()
    {
        foreach (var a in StaffAccounts)
        {
            var user = await EnsureUserAsync(a.UserName, a.Name, $"{a.UserName}@demo.maakom.invalid", null, a.Role);
            if (a.OrgCode is not null && await _orgs.FirstOrDefaultAsync(o => o.Code == a.OrgCode) is { } org
                && !await _members.AnyAsync(m => m.UserId == user.Id))
            {
                await _members.InsertAsync(new OrganizationMember(_guid.Create(), user.Id, org.Id, a.Description) { ProfessionalLicense = a.License }, autoSave: true);
            }
        }
    }

    public async Task<Volo.Abp.Identity.IdentityUser> EnsureUserAsync(string userName, string name, string email, string? phone, string role)
    {
        var user = await _users.FindByNameAsync(userName);
        if (user is null)
        {
            user = new Volo.Abp.Identity.IdentityUser(_guid.Create(), userName, email) { Name = name };
            user.SetEmailConfirmed(true);
            if (phone is not null) user.SetPhoneNumber(phone, true);
            (await _users.CreateAsync(user, DemoPassword)).CheckErrors();
        }
        if (!await _users.IsInRoleAsync(user, role))
        {
            (await _users.AddToRoleAsync(user, role)).CheckErrors();
        }
        return user;
    }
}
