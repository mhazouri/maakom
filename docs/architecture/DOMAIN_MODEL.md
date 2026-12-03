# Domain and Database Model

PostgreSQL 17 + PostGIS. Business tables are prefixed `Mk`; ABP module tables keep their `Abp*` / `OpenIddict*` names.
All timestamps are `timestamp with time zone` in UTC (ABP clock kind = UTC). Aggregates use ABP auditing columns
(`CreationTime`, `CreatorId`, `LastModificationTime`, soft delete where FullAudited) and a `ConcurrencyStamp` for optimistic
concurrency. Migration: `backend/src/Maakom.EntityFrameworkCore/Migrations/*_Initial.cs`.

## Entity relationship overview

```mermaid
erDiagram
    Organization ||--o{ Jurisdiction : "acts for"
    Organization ||--o{ OrganizationMember : has
    Organization ||--o| InsuranceCompany : "is"
    Organization ||--o{ Embassy : "is"
    Citizen ||--o{ Dependent : has
    Citizen ||--o{ EmergencyContact : has
    Citizen ||--o{ CitizenDevice : registers
    Citizen ||--o{ TravelRecord : travels
    Citizen ||--o{ CitizenCoverage : "is covered by"
    BorderCrossingEvent }o--o| TravelRecord : "creates/closes"
    InsurancePolicy ||--o{ CoverageBenefit : defines
    InsurancePolicy ||--o{ CoverageExclusion : defines
    CitizenCoverage }o--|| InsurancePolicy : under
    CitizenCoverage }o--o| InsuranceCompany : "allocated to"
    Citizen ||--o{ EmergencyCase : "patient of"
    EmergencyCase }o--o| InsuranceCompany : "referred to"
    EmergencyCase }o--o| Hospital : "treated at"
    EmergencyCase ||--o{ CaseAssignment : history
    EmergencyCase ||--o{ CaseLocation : locations
    EmergencyCase ||--o{ CaseTimelineEvent : timeline
    EmergencyCase ||--o{ StateTransition : transitions
    EmergencyCase ||--o{ CaseNote : notes
    EmergencyCase ||--o{ ConsularAssistanceRecord : consular
    EmergencyCase ||--o{ HospitalAdmission : admissions
    EmergencyCase ||--o{ GuaranteeOfPayment : GOPs
    EmergencyCase ||--o{ MedicalEvacuation : evacuations
    MedicalEvacuation ||--o{ EvacuationSegment : segments
    MedicalEvacuation ||--o{ MedicalClearance : clearances
    MedicalEvacuation }o--o| TransportProvider : "operated by"
    EmergencyCase ||--o{ Conversation : conversations
    Conversation ||--o{ Message : messages
    EmergencyCase ||--o{ Attachment : documents
    EmergencyCase ||--o{ SlaInstance : clocks
    SlaPolicy ||--o{ SlaInstance : defines
    EmergencyCase ||--o{ Escalation : escalations
    EmergencyCase ||--o{ ExceptionalCoverageRequest : "ex-gratia"
    EmergencyCase ||--o{ CrashEvent : "created from"
    NotificationTemplate ||--o{ Notification : renders
    Notification ||--o{ NotificationDelivery : "external copies"
```

## Entities (required list → implementation)

| Required entity | Table / type | Notes |
|---|---|---|
| User, Role, Permission | `AbpUsers`, `AbpRoles`, `AbpPermissionGrants` (ABP Identity / PermissionManagement) | roles in `MaakomRoles`, grants from `MaakomPermissionMatrix` |
| Organization, Jurisdiction | `MkOrganizations`, `MkJurisdictions`, `MkOrganizationMembers` | org types: operations centre, insurer, assistance, embassy, evacuation provider, regulator… |
| Citizen, Dependent, EmergencyContact | `MkCitizens`, `MkDependents`, `MkEmergencyContacts`, `MkCitizenDevices` | national id unique + check constraint (10 chars); family-follow grant on `Dependent.CanFollowCases` |
| TravelRecord, BorderCrossingEvent | `MkTravelRecords`, `MkBorderCrossingEvents` | unique `ExternalEventId` (dedup); processing status Processed/Duplicate/OutOfOrder/Ignored |
| InsuranceCompany, InsurancePolicy, CoverageBenefit, CoverageExclusion, CitizenCoverage | `MkInsuranceCompanies`, `MkInsurancePolicies`, `MkCoverageBenefits`, `MkCoverageExclusions`, `MkCitizenCoverages` | pool share, termination rule, grace hours; certificate number from DB sequence |
| EmergencyCase, CaseAssignment, CaseLocation, CaseTimelineEvent, CaseNote | `MkEmergencyCases` … | unique `ReferenceNumber`; unique (`ReportedByUserId`, `ClientRequestId`) for idempotency; six status columns |
| (transition history) | `MkStateTransitions` | machine, from, to, reason, actor, correlation id |
| Hospital, HospitalAdmission | `MkHospitals` (`geography(point,4326)` + GiST index), `MkHospitalAdmissions` | nearest-hospital query uses `ST_DWithin`/distance |
| GuaranteeOfPayment | `MkGuaranteesOfPayment` | check constraint amount > 0; currency ISO-4217; PDF stored as attachment |
| MedicalEvacuation, EvacuationSegment, MedicalClearance, TransportProvider | `MkMedicalEvacuations`, `MkEvacuationSegments` (unique evac+sequence), `MkMedicalClearances`, `MkTransportProviders` | 14 milestones |
| Embassy | `MkEmbassies` (+ `MkConsularAssistance`) | contacts are placeholders |
| Conversation, Message, Attachment | `MkConversations` (unique case+type), `MkMessages` (unique sender+client id), `MkAttachments` (size check, unique storage key) |
| Notification | `MkNotifications`, `MkNotificationDeliveries`, `MkNotificationTemplates` | |
| SLAPolicy, SLAInstance, Escalation | `MkSlaPolicies` (check target>0), `MkSlaInstances` (index status+due), `MkEscalations` | |
| ExceptionalCoverageRequest | `MkExceptionalCoverageRequests` | |
| AuditLog | `AbpAuditLogs` (HTTP/ABP) + `MkAuditTrail` (business, redacted) | |
| IntegrationEvent, OutboxMessage, InboxMessage | `MkIntegrationEvents`, `MkOutboxMessages` (jsonb payload), `MkInboxMessages` (unique source+message id) | |
| (additional) | `MkCrashEvents`, `MkCountries`, `MkExchangeRates`, `MkContentArticles` | |

Sequences: `case_reference_seq` (MAK-YYYY-NNNNNN), `gop_reference_seq`, `exceptional_reference_seq`, `coverage_certificate_seq`.

## Data separation

- **Citizen-visible vs internal**: `CaseVisibility` on timeline events, notes and attachments (Citizen < Partner < Internal).
- **Organisation / jurisdiction isolation**: enforced in queries by `CaseAccessPolicy` (insurer of referral, assistance provider,
  embassy jurisdiction, reporting organisation).
- **Synthetic data only**: `Citizen.IsSynthetic`, `Organization.IsFictional`, `Hospital.IsFictional`, `Embassy.IsFictionalContact`,
  `GuaranteeOfPayment.IsDemonstration`, `InsurancePolicy.IsDemonstration`.
