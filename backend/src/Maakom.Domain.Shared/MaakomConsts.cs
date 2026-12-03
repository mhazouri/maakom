namespace Maakom;

public static class MaakomConsts
{
    public const string DbTablePrefix = "Mk";
    public const string DbSchema = null!;

    /// <summary>Operational timezone of the National Operations Centre.</summary>
    public const string OperationsTimeZone = "Asia/Riyadh";

    public const string HomeCountryCode = "SA";

    public const int MaxNameLength = 128;
    public const int MaxDescriptionLength = 4000;
    public const int MaxMessageLength = 4000;
    public const int MaxReasonLength = 1000;
    public const int MaxPhoneLength = 32;
    public const int MaxReferenceLength = 64;
    public const int NationalIdLength = 10;

    public const string DemoBanner = "DEMONSTRATION ENVIRONMENT – SYNTHETIC DATA – NOT AN OPERATIONAL SERVICE";
}

/// <summary>Role names. Roles are coarse groupings; the backend enforces fine-grained permissions and resource-level rules.</summary>
public static class MaakomRoles
{
    public const string Citizen = "Citizen";
    public const string OperationsOfficer = "OperationsOfficer";
    public const string OperationsSupervisor = "OperationsSupervisor";
    public const string InsuranceOfficer = "InsuranceOfficer";
    public const string InsuranceSupervisor = "InsuranceSupervisor";
    public const string InternationalAssistanceOfficer = "InternationalAssistanceOfficer";
    public const string EmbassyOfficer = "EmbassyOfficer";
    public const string MedicalEvacuationCoordinator = "MedicalEvacuationCoordinator";
    public const string MedicalReviewer = "MedicalReviewer";
    public const string GovernanceReviewer = "GovernanceReviewer";
    public const string ExceptionalCoverageApprover = "ExceptionalCoverageApprover";
    public const string SystemAdministrator = "SystemAdministrator";
    public const string Auditor = "Auditor";

    public static readonly string[] All =
    [
        Citizen, OperationsOfficer, OperationsSupervisor, InsuranceOfficer, InsuranceSupervisor,
        InternationalAssistanceOfficer, EmbassyOfficer, MedicalEvacuationCoordinator, MedicalReviewer,
        GovernanceReviewer, ExceptionalCoverageApprover, SystemAdministrator, Auditor
    ];

    /// <summary>Roles that belong to the National Operations Centre and see every case.</summary>
    public static readonly string[] NationalOperations =
    [
        OperationsOfficer, OperationsSupervisor, MedicalEvacuationCoordinator, MedicalReviewer
    ];

    /// <summary>Oversight roles with read access to every case (no operational write access).</summary>
    public static readonly string[] Oversight =
    [
        GovernanceReviewer, ExceptionalCoverageApprover, SystemAdministrator, Auditor
    ];
}

public static class MaakomErrorCodes
{
    public const string InvalidTransition = "Maakom:InvalidTransition";
    public const string CaseNotActive = "Maakom:CaseNotActive";
    public const string ReasonRequired = "Maakom:ReasonRequired";
    public const string NotAuthorizedForCase = "Maakom:NotAuthorizedForCase";
    public const string CitizenProfileMissing = "Maakom:CitizenProfileMissing";
    public const string InsurerNotAssigned = "Maakom:InsurerNotAssigned";
    public const string HospitalRequired = "Maakom:HospitalRequired";
    public const string GopNotFoundForCase = "Maakom:GopNotFoundForCase";
    public const string EvacuationPrerequisitesMissing = "Maakom:EvacuationPrerequisitesMissing";
    public const string FileRejected = "Maakom:FileRejected";
    public const string DemoModeOnly = "Maakom:DemoModeOnly";
    public const string WebhookSignatureInvalid = "Maakom:WebhookSignatureInvalid";
    public const string CurrencyMismatch = "Maakom:CurrencyMismatch";
    public const string ExceptionalRequestPending = "Maakom:ExceptionalRequestPending";
    public const string CoverageNotIneligible = "Maakom:CoverageNotIneligible";
    public const string ClinicalAuthorityRequired = "Maakom:ClinicalAuthorityRequired";
    public const string LocationSharingDisabled = "Maakom:LocationSharingDisabled";
    public const string ValidationFailed = "Maakom:ValidationFailed";
}
