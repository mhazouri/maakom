using Maakom.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;

namespace Maakom.Permissions;

/// <summary>Fine-grained permissions. The backend enforces these plus resource-level (organisation / jurisdiction / ownership) rules.</summary>
public static class MaakomPermissions
{
    public const string GroupName = "Maakom";

    public static class Citizen
    {
        public const string SelfService = GroupName + ".Citizen";
        public const string Sos = SelfService + ".Sos";
    }

    public static class Cases
    {
        public const string Default = GroupName + ".Cases";
        public const string Create = Default + ".Create";
        public const string Acknowledge = Default + ".Acknowledge";
        public const string Assign = Default + ".Assign";
        public const string Escalate = Default + ".Escalate";
        public const string Update = Default + ".Update";
        public const string ViewInternal = Default + ".ViewInternal";
        public const string ViewAudit = Default + ".ViewAudit";
        public const string VerifyCoverage = Default + ".VerifyCoverage";
        public const string Refer = Default + ".Refer";
        public const string Resolve = Default + ".Resolve";
        public const string Close = Default + ".Close";
        public const string Reopen = Default + ".Reopen";
        public const string Cancel = Default + ".Cancel";
        public const string NotifyEmbassy = Default + ".NotifyEmbassy";
        public const string IdentifyPatient = Default + ".IdentifyPatient";
    }

    public static class Insurance
    {
        public const string Default = GroupName + ".Insurance";
        public const string Respond = Default + ".Respond";
        public const string AssignAssistance = Default + ".AssignAssistance";
        public const string GopRequest = Default + ".Gop.Request";
        public const string GopIssue = Default + ".Gop.Issue";
    }

    public static class Treatment
    {
        public const string Manage = GroupName + ".Treatment.Manage";
        public const string PublishUpdate = GroupName + ".Treatment.PublishUpdate";
    }

    public static class Evacuation
    {
        public const string Default = GroupName + ".Evacuation";
        public const string Manage = Default + ".Manage";
        public const string MedicalClearance = Default + ".MedicalClearance";
        public const string FinancialApproval = Default + ".FinancialApproval";
    }

    public static class Exceptional
    {
        public const string Default = GroupName + ".Exceptional";
        public const string Request = Default + ".Request";
        public const string Review = Default + ".Review";
    }

    public static class Embassy
    {
        public const string Default = GroupName + ".Embassy";
        public const string CreateCase = Default + ".CreateCase";
        public const string RecordAssistance = Default + ".RecordAssistance";
    }

    public static class Messaging
    {
        public const string Send = GroupName + ".Messaging.Send";
    }

    public static class Documents
    {
        public const string Upload = GroupName + ".Documents.Upload";
    }

    public static class Dashboards
    {
        public const string Operations = GroupName + ".Dashboards.Operations";
        public const string Insurance = GroupName + ".Dashboards.Insurance";
        public const string Embassy = GroupName + ".Dashboards.Embassy";
    }

    public static class Governance
    {
        public const string Default = GroupName + ".Governance";
        public const string Reports = Default + ".Reports";
        public const string Audit = Default + ".Audit";
    }

    public static class Admin
    {
        public const string Default = GroupName + ".Admin";
        public const string Users = Default + ".Users";
        public const string Organizations = Default + ".Organizations";
        public const string Settings = Default + ".Settings";
        public const string Policies = Default + ".Policies";
        public const string ReferenceData = Default + ".ReferenceData";
        public const string Templates = Default + ".Templates";
        public const string Integrations = Default + ".Integrations";
    }

    public static class Simulator
    {
        public const string Default = GroupName + ".Simulator";
        public const string ResetDemo = Default + ".ResetDemo";
    }
}

public class MaakomPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var g = context.AddGroup(MaakomPermissions.GroupName, L("Permission:Maakom"));

        var citizen = g.AddPermission(MaakomPermissions.Citizen.SelfService, L("Citizen self-service"));
        citizen.AddChild(MaakomPermissions.Citizen.Sos, L("Submit emergency request"));

        var cases = g.AddPermission(MaakomPermissions.Cases.Default, L("View cases (scope-filtered)"));
        foreach (var p in new[]
                 {
                     MaakomPermissions.Cases.Create, MaakomPermissions.Cases.Acknowledge, MaakomPermissions.Cases.Assign,
                     MaakomPermissions.Cases.Escalate, MaakomPermissions.Cases.Update, MaakomPermissions.Cases.ViewInternal,
                     MaakomPermissions.Cases.ViewAudit, MaakomPermissions.Cases.VerifyCoverage, MaakomPermissions.Cases.Refer,
                     MaakomPermissions.Cases.Resolve, MaakomPermissions.Cases.Close, MaakomPermissions.Cases.Reopen,
                     MaakomPermissions.Cases.Cancel, MaakomPermissions.Cases.NotifyEmbassy, MaakomPermissions.Cases.IdentifyPatient
                 })
        {
            cases.AddChild(p, L(p));
        }

        var ins = g.AddPermission(MaakomPermissions.Insurance.Default, L("Insurance workspace"));
        ins.AddChild(MaakomPermissions.Insurance.Respond, L("Respond to referrals"));
        ins.AddChild(MaakomPermissions.Insurance.AssignAssistance, L("Assign assistance provider"));
        ins.AddChild(MaakomPermissions.Insurance.GopRequest, L("Request GOP"));
        ins.AddChild(MaakomPermissions.Insurance.GopIssue, L("Approve and issue GOP"));

        g.AddPermission(MaakomPermissions.Treatment.Manage, L("Coordinate hospital and treatment"));
        g.AddPermission(MaakomPermissions.Treatment.PublishUpdate, L("Publish operational updates"));

        var evac = g.AddPermission(MaakomPermissions.Evacuation.Default, L("Medical evacuation"));
        evac.AddChild(MaakomPermissions.Evacuation.Manage, L("Manage evacuation"));
        evac.AddChild(MaakomPermissions.Evacuation.MedicalClearance, L("Record clinical fit-to-fly decision"));
        evac.AddChild(MaakomPermissions.Evacuation.FinancialApproval, L("Record financial approval"));

        var exc = g.AddPermission(MaakomPermissions.Exceptional.Default, L("Exceptional coverage"));
        exc.AddChild(MaakomPermissions.Exceptional.Request, L("Submit exceptional request"));
        exc.AddChild(MaakomPermissions.Exceptional.Review, L("Approve or reject exceptional request"));

        var emb = g.AddPermission(MaakomPermissions.Embassy.Default, L("Embassy workspace"));
        emb.AddChild(MaakomPermissions.Embassy.CreateCase, L("Register case on behalf of a citizen"));
        emb.AddChild(MaakomPermissions.Embassy.RecordAssistance, L("Record consular assistance"));

        g.AddPermission(MaakomPermissions.Messaging.Send, L("Send case messages"));
        g.AddPermission(MaakomPermissions.Documents.Upload, L("Upload case documents"));

        g.AddPermission(MaakomPermissions.Dashboards.Operations, L("Operations dashboard"));
        g.AddPermission(MaakomPermissions.Dashboards.Insurance, L("Insurance dashboard"));
        g.AddPermission(MaakomPermissions.Dashboards.Embassy, L("Embassy dashboard"));

        var gov = g.AddPermission(MaakomPermissions.Governance.Default, L("Governance dashboard"));
        gov.AddChild(MaakomPermissions.Governance.Reports, L("Download reports"));
        gov.AddChild(MaakomPermissions.Governance.Audit, L("Audit trail"));

        var admin = g.AddPermission(MaakomPermissions.Admin.Default, L("Administration"));
        foreach (var p in new[]
                 {
                     MaakomPermissions.Admin.Users, MaakomPermissions.Admin.Organizations, MaakomPermissions.Admin.Settings,
                     MaakomPermissions.Admin.Policies, MaakomPermissions.Admin.ReferenceData, MaakomPermissions.Admin.Templates,
                     MaakomPermissions.Admin.Integrations
                 })
        {
            admin.AddChild(p, L(p));
        }

        var sim = g.AddPermission(MaakomPermissions.Simulator.Default, L("Integration simulator (demo)"));
        sim.AddChild(MaakomPermissions.Simulator.ResetDemo, L("Reset demonstration data"));
    }

    private static LocalizableString L(string name) => LocalizableString.Create<MaakomResource>(name);
}
