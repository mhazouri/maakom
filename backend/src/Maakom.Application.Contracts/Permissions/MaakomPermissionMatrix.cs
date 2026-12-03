using P = Maakom.Permissions.MaakomPermissions;

namespace Maakom.Permissions;

/// <summary>
/// Least-privilege role → permission matrix. Used to seed role grants and to generate docs/security/PERMISSIONS_MATRIX.md.
/// Resource-level rules (own case / own insurer / own jurisdiction) are applied in addition to these grants.
/// </summary>
public static class MaakomPermissionMatrix
{
    public static readonly IReadOnlyDictionary<string, string[]> RolePermissions = new Dictionary<string, string[]>
    {
        [MaakomRoles.Citizen] =
        [
            P.Citizen.SelfService, P.Citizen.Sos, P.Cases.Default, P.Messaging.Send, P.Documents.Upload
        ],
        [MaakomRoles.OperationsOfficer] =
        [
            P.Cases.Default, P.Cases.Create, P.Cases.Acknowledge, P.Cases.Assign, P.Cases.Escalate, P.Cases.Update,
            P.Cases.ViewInternal, P.Cases.VerifyCoverage, P.Cases.Refer, P.Cases.Resolve, P.Cases.Close, P.Cases.Cancel,
            P.Cases.NotifyEmbassy, P.Cases.IdentifyPatient,
            P.Insurance.GopRequest, P.Treatment.Manage, P.Treatment.PublishUpdate, P.Evacuation.Default, P.Evacuation.Manage,
            P.Exceptional.Default, P.Exceptional.Request, P.Messaging.Send, P.Documents.Upload, P.Dashboards.Operations
        ],
        [MaakomRoles.OperationsSupervisor] =
        [
            P.Cases.Default, P.Cases.Create, P.Cases.Acknowledge, P.Cases.Assign, P.Cases.Escalate, P.Cases.Update,
            P.Cases.ViewInternal, P.Cases.ViewAudit, P.Cases.VerifyCoverage, P.Cases.Refer, P.Cases.Resolve, P.Cases.Close,
            P.Cases.Reopen, P.Cases.Cancel, P.Cases.NotifyEmbassy, P.Cases.IdentifyPatient,
            P.Insurance.GopRequest, P.Treatment.Manage, P.Treatment.PublishUpdate, P.Evacuation.Default, P.Evacuation.Manage,
            P.Exceptional.Default, P.Exceptional.Request, P.Messaging.Send, P.Documents.Upload, P.Dashboards.Operations,
            P.Governance.Default
        ],
        [MaakomRoles.InsuranceOfficer] =
        [
            P.Cases.Default, P.Insurance.Default, P.Insurance.Respond, P.Insurance.AssignAssistance, P.Insurance.GopRequest,
            P.Insurance.GopIssue, P.Treatment.Manage, P.Treatment.PublishUpdate, P.Evacuation.Default, P.Evacuation.Manage,
            P.Evacuation.FinancialApproval, P.Messaging.Send, P.Documents.Upload, P.Dashboards.Insurance
        ],
        [MaakomRoles.InsuranceSupervisor] =
        [
            P.Cases.Default, P.Insurance.Default, P.Insurance.Respond, P.Insurance.AssignAssistance, P.Insurance.GopRequest,
            P.Insurance.GopIssue, P.Treatment.Manage, P.Treatment.PublishUpdate, P.Evacuation.Default, P.Evacuation.Manage,
            P.Evacuation.FinancialApproval, P.Messaging.Send, P.Documents.Upload, P.Dashboards.Insurance
        ],
        [MaakomRoles.InternationalAssistanceOfficer] =
        [
            // Coordinates on behalf of the insurer; cannot issue GOPs or approve finances.
            P.Cases.Default, P.Insurance.Default, P.Insurance.GopRequest, P.Treatment.Manage, P.Treatment.PublishUpdate,
            P.Evacuation.Default, P.Evacuation.Manage, P.Messaging.Send, P.Documents.Upload, P.Dashboards.Insurance
        ],
        [MaakomRoles.EmbassyOfficer] =
        [
            // No GOP, insurance approval or unrestricted medical-document access.
            P.Cases.Default, P.Embassy.Default, P.Embassy.CreateCase, P.Embassy.RecordAssistance, P.Messaging.Send,
            P.Documents.Upload, P.Dashboards.Embassy
        ],
        [MaakomRoles.MedicalEvacuationCoordinator] =
        [
            P.Cases.Default, P.Cases.ViewInternal, P.Treatment.PublishUpdate, P.Evacuation.Default, P.Evacuation.Manage,
            P.Messaging.Send, P.Documents.Upload, P.Dashboards.Operations
        ],
        [MaakomRoles.MedicalReviewer] =
        [
            P.Cases.Default, P.Cases.ViewInternal, P.Evacuation.Default, P.Evacuation.MedicalClearance, P.Documents.Upload,
            P.Messaging.Send
        ],
        [MaakomRoles.GovernanceReviewer] =
        [
            P.Cases.Default, P.Governance.Default, P.Governance.Reports, P.Dashboards.Operations
        ],
        [MaakomRoles.ExceptionalCoverageApprover] =
        [
            P.Cases.Default, P.Cases.ViewInternal, P.Exceptional.Default, P.Exceptional.Review, P.Evacuation.Default,
            P.Evacuation.FinancialApproval, P.Governance.Default
        ],
        [MaakomRoles.SystemAdministrator] =
        [
            P.Admin.Default, P.Admin.Users, P.Admin.Organizations, P.Admin.Settings, P.Admin.Policies, P.Admin.ReferenceData,
            P.Admin.Templates, P.Admin.Integrations, P.Simulator.Default, P.Simulator.ResetDemo, P.Cases.Default,
            P.Governance.Default, P.Dashboards.Operations
        ],
        [MaakomRoles.Auditor] =
        [
            P.Cases.Default, P.Cases.ViewInternal, P.Cases.ViewAudit, P.Governance.Default, P.Governance.Reports, P.Governance.Audit
        ],
    };
}
