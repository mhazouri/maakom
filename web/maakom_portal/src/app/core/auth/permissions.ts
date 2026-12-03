/** Permission names granted by the server (`MeDto.grantedPermissions`). Mirrors MaakomPermissions on the backend. */
export const P = {
  Cases: {
    Default: 'Maakom.Cases',
    Create: 'Maakom.Cases.Create',
    Acknowledge: 'Maakom.Cases.Acknowledge',
    Assign: 'Maakom.Cases.Assign',
    Escalate: 'Maakom.Cases.Escalate',
    Update: 'Maakom.Cases.Update',
    ViewInternal: 'Maakom.Cases.ViewInternal',
    ViewAudit: 'Maakom.Cases.ViewAudit'
  },
  Insurance: {
    Default: 'Maakom.Insurance',
    Respond: 'Maakom.Insurance.Respond',
    GopIssue: 'Maakom.Insurance.Gop.Issue'
  },
  Evacuation: {
    Default: 'Maakom.Evacuation',
    Manage: 'Maakom.Evacuation.Manage',
    MedicalClearance: 'Maakom.Evacuation.MedicalClearance',
    FinancialApproval: 'Maakom.Evacuation.FinancialApproval'
  },
  Exceptional: {
    Default: 'Maakom.Exceptional',
    Request: 'Maakom.Exceptional.Request',
    Review: 'Maakom.Exceptional.Review'
  },
  Embassy: {
    Default: 'Maakom.Embassy',
    CreateCase: 'Maakom.Embassy.CreateCase',
    RecordAssistance: 'Maakom.Embassy.RecordAssistance'
  },
  Documents: { Upload: 'Maakom.Documents.Upload' },
  Messaging: { Send: 'Maakom.Messaging.Send' },
  Dashboards: {
    Operations: 'Maakom.Dashboards.Operations',
    Insurance: 'Maakom.Dashboards.Insurance',
    Embassy: 'Maakom.Dashboards.Embassy'
  },
  Governance: {
    Default: 'Maakom.Governance',
    Reports: 'Maakom.Governance.Reports',
    Audit: 'Maakom.Governance.Audit'
  },
  Admin: {
    Default: 'Maakom.Admin',
    Users: 'Maakom.Admin.Users',
    Organizations: 'Maakom.Admin.Organizations',
    Settings: 'Maakom.Admin.Settings',
    Policies: 'Maakom.Admin.Policies',
    ReferenceData: 'Maakom.Admin.ReferenceData',
    Templates: 'Maakom.Admin.Templates'
  },
  Simulator: { Default: 'Maakom.Simulator', ResetDemo: 'Maakom.Simulator.ResetDemo' }
} as const;

export const ROLES = {
  OperationsOfficer: 'OperationsOfficer',
  OperationsSupervisor: 'OperationsSupervisor',
  InsuranceOfficer: 'InsuranceOfficer',
  InsuranceSupervisor: 'InsuranceSupervisor',
  InternationalAssistanceOfficer: 'InternationalAssistanceOfficer',
  EmbassyOfficer: 'EmbassyOfficer',
  MedicalEvacuationCoordinator: 'MedicalEvacuationCoordinator',
  MedicalReviewer: 'MedicalReviewer',
  GovernanceReviewer: 'GovernanceReviewer',
  ExceptionalCoverageApprover: 'ExceptionalCoverageApprover',
  SystemAdministrator: 'SystemAdministrator',
  Auditor: 'Auditor',
  Citizen: 'Citizen'
} as const;

export const ALL_STAFF_ROLES = Object.values(ROLES).filter((r) => r !== 'Citizen');
