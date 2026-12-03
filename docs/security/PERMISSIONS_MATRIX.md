# Roles and Permissions Matrix

Generated from the live permission grants (`GET /api/app/admin/permission-matrix`), which are seeded from
`backend/src/Maakom.Application.Contracts/Permissions/MaakomPermissionMatrix.cs`. **✓** = granted.
Permissions are necessary but not sufficient: every case action is also checked against the caller's resource scope
(own case / family grant, insurer of referral, assistance provider, embassy jurisdiction) – see ADR-0007.

| Code | Role | Users | Scope rule |
|---|---|---|---|
| CIT | Citizen | 6 | own cases + cases of family members who granted follow permission (read-only) |
| OPS | OperationsOfficer | 2 | all cases |
| SUP | OperationsSupervisor | 1 | all cases |
| INS | InsuranceOfficer | 3 | cases referred to own insurer |
| INSS | InsuranceSupervisor | 1 | cases referred to own insurer |
| AST | InternationalAssistanceOfficer | 1 | cases assigned to own assistance company |
| EMB | EmbassyOfficer | 3 | cases in jurisdiction countries or registered by own embassy |
| EVC | MedicalEvacuationCoordinator | 1 | all cases |
| MED | MedicalReviewer | 1 | all cases |
| GOV | GovernanceReviewer | 1 | all cases (read) |
| EXA | ExceptionalCoverageApprover | 1 | all cases (read) + exceptional queue |
| ADM | SystemAdministrator | 1 | configuration; case read without medical documents |
| AUD | Auditor | 1 | all cases (read) + audit trail |

| Permission | CIT | OPS | SUP | INS | INSS | AST | EMB | EVC | MED | GOV | EXA | ADM | AUD |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `Maakom.Admin` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Integrations` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Organizations` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Policies` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.ReferenceData` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Settings` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Templates` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Admin.Users` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Cases` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| `Maakom.Cases.Acknowledge` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Assign` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Cancel` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Close` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Create` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Escalate` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.IdentifyPatient` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.NotifyEmbassy` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Refer` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Reopen` |  |  | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Resolve` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.Update` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.VerifyCoverage` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Cases.ViewAudit` |  |  | ✓ |  |  |  |  |  |  |  |  |  | ✓ |
| `Maakom.Cases.ViewInternal` |  | ✓ | ✓ |  |  |  |  | ✓ | ✓ |  | ✓ |  | ✓ |
| `Maakom.Citizen` | ✓ |  |  |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Citizen.Sos` | ✓ |  |  |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Dashboards.Embassy` |  |  |  |  |  |  | ✓ |  |  |  |  |  |  |
| `Maakom.Dashboards.Insurance` |  |  |  | ✓ | ✓ | ✓ |  |  |  |  |  |  |  |
| `Maakom.Dashboards.Operations` |  | ✓ | ✓ |  |  |  |  | ✓ |  | ✓ |  | ✓ |  |
| `Maakom.Documents.Upload` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |  |  |  |  |
| `Maakom.Embassy` |  |  |  |  |  |  | ✓ |  |  |  |  |  |  |
| `Maakom.Embassy.CreateCase` |  |  |  |  |  |  | ✓ |  |  |  |  |  |  |
| `Maakom.Embassy.RecordAssistance` |  |  |  |  |  |  | ✓ |  |  |  |  |  |  |
| `Maakom.Evacuation` |  | ✓ | ✓ | ✓ | ✓ | ✓ |  | ✓ | ✓ |  | ✓ |  |  |
| `Maakom.Evacuation.FinancialApproval` |  |  |  | ✓ | ✓ |  |  |  |  |  | ✓ |  |  |
| `Maakom.Evacuation.Manage` |  | ✓ | ✓ | ✓ | ✓ | ✓ |  | ✓ |  |  |  |  |  |
| `Maakom.Evacuation.MedicalClearance` |  |  |  |  |  |  |  |  | ✓ |  |  |  |  |
| `Maakom.Exceptional` |  | ✓ | ✓ |  |  |  |  |  |  |  | ✓ |  |  |
| `Maakom.Exceptional.Request` |  | ✓ | ✓ |  |  |  |  |  |  |  |  |  |  |
| `Maakom.Exceptional.Review` |  |  |  |  |  |  |  |  |  |  | ✓ |  |  |
| `Maakom.Governance` |  |  | ✓ |  |  |  |  |  |  | ✓ | ✓ | ✓ | ✓ |
| `Maakom.Governance.Audit` |  |  |  |  |  |  |  |  |  |  |  |  | ✓ |
| `Maakom.Governance.Reports` |  |  |  |  |  |  |  |  |  | ✓ |  |  | ✓ |
| `Maakom.Insurance` |  |  |  | ✓ | ✓ | ✓ |  |  |  |  |  |  |  |
| `Maakom.Insurance.AssignAssistance` |  |  |  | ✓ | ✓ |  |  |  |  |  |  |  |  |
| `Maakom.Insurance.Gop.Issue` |  |  |  | ✓ | ✓ |  |  |  |  |  |  |  |  |
| `Maakom.Insurance.Gop.Request` |  | ✓ | ✓ | ✓ | ✓ | ✓ |  |  |  |  |  |  |  |
| `Maakom.Insurance.Respond` |  |  |  | ✓ | ✓ |  |  |  |  |  |  |  |  |
| `Maakom.Messaging.Send` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |  |  |  |  |
| `Maakom.Simulator` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Simulator.ResetDemo` |  |  |  |  |  |  |  |  |  |  |  | ✓ |  |
| `Maakom.Treatment.Manage` |  | ✓ | ✓ | ✓ | ✓ | ✓ |  |  |  |  |  |  |  |
| `Maakom.Treatment.PublishUpdate` |  | ✓ | ✓ | ✓ | ✓ | ✓ |  | ✓ |  |  |  |  |  |

## Notable least-privilege rules

- Only **InsuranceOfficer/InsuranceSupervisor** of the referred insurer can approve/issue a GOP (`Maakom.Insurance.Gop.Issue`).
- Only **MedicalReviewer** records fit-to-fly clearance; only **ExceptionalCoverageApprover** decides exceptional coverage, and never their own request.
- **EmbassyOfficer** cannot see GOPs, financial references or medical documents, and can only register cases in its jurisdiction.
- **SystemAdministrator** manages configuration and the simulator but cannot download medical documents.
- **Auditor** and **GovernanceReviewer** are read-only (no messages, notes or actions).
- Reopening a closed case requires **OperationsSupervisor** and a reason.
