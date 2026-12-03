# Requirements Traceability Matrix – MA'AKOM

Links every requirement of the [SRS](SRS.md) to its implementation and to the **executed** evidence recorded in
[TEST_REPORT.md](../../TEST_REPORT.md).

Status: ✅ implemented and covered by automated tests that were run · 🟡 implemented; automated evidence covers the backend
or part of the requirement, the remainder was checked by exploratory runs or not at all (stated) · ❌ not implemented.

Evidence keys: **U** backend unit tests (`backend/test/Maakom.UnitTests`) · **I** backend integration tests (real host +
PostGIS, `backend/test/Maakom.IntegrationTests`) · **S1–S10** API scenarios (`tests/end-to-end/api-scenarios/run_scenarios.py`)
· **PK** PKCE sign-in check · **PC** persistence check · **LT** load test · **PW** Playwright browser tests
(`tests/end-to-end/playwright/tests`) · **NG** portal unit tests (vitest) · **FL** Flutter unit/widget/integration tests.

## Functional requirements

| Req | Implementation (main locations) | Evidence | Status |
|---|---|---|---|
| IAM-01 OIDC, code + PKCE | `HttpApi.Host` OpenIddict server, `Pages/Account/Login`, `Data/OpenIddictSeeder`; portal `core/auth`; Flutter `core/auth` | PK (ops.officer, citizen.france); PW portal + citizen sign-in, OIDC discovery; NG `guards.spec`; FL `pkce_auth_test` | ✅ |
| IAM-02 National identity abstraction + demo flow | `IIdentityVerificationProvider`, mock-services Nafath simulation, sign-in page "National ID (Nafath – simulated)" | PW `citizen-web.spec` (Nafath code + approval) | ✅ |
| IAM-03 13 roles, least-privilege matrix | `MaakomRoles`, `MaakomPermissions`, `MaakomPermissionMatrix`; [PERMISSIONS_MATRIX.md](../security/PERMISSIONS_MATRIX.md) | U `Permission_matrix_enforces_least_privilege`; I `Only_insurers_issue_gops_and_only_approvers_decide_exceptional_coverage`; S9; PW role navigation, audit export 403 | ✅ |
| IAM-04 Resource-level authorisation | `ActorScopeProvider`, `CaseAccessPolicy` (out of scope → 404) | U `Citizen_sees_only_…`, `Insurer_sees_only_…`, `Embassy_sees_only_…`, `Role_without_scope_sees_nothing`; I `Citizen_cannot_access_…`, `Insurer_cannot_access_…`, `Embassy_is_limited_…`; S9; PW insurer "Case not found" | ✅ |
| IAM-05 Demo accounts per role | `Data/IdentitySeeder`, landing page | every S/PW run signs in with them | ✅ |
| CIT-01 Onboarding, language, privacy, login/logout | Flutter `features/onboarding`, `features/auth`, `core/auth` | FL `router_flow_test`, `pkce_auth_test`; PW first run (language → onboarding → privacy → sign-in) | ✅ |
| CIT-02 Profile, dependents, contacts | `CitizenAppService`; Flutter `features/profile` | U `Citizen_sees_only_own_and_explicitly_followed_cases`; UI not covered by automated tests | 🟡 |
| CIT-03 Home, insurance card, SOS, active case | Flutter `features/home`, `features/insurance`, `widgets/` | FL `widgets_test` (card states, SOS button); PW home shows *Active* card and 112 guidance | ✅ |
| CIT-04 SOS (idempotent, offline queue, cancel, guidance) | `CaseIntakeService` (lock + unique index), Flutter `core/sos/sos_queue.dart`, `features/sos` | I `Sos_is_persisted_…_idempotent_under_concurrency`, `Citizen_may_cancel_…`, `Sos_is_accepted_even_without_active_coverage`; S2, S7; FL `sos_queue_test`, `integration_test/sos_queue_flow_test`; PW SOS confirmed by server, offline SOS → exactly one case | ✅ |
| CIT-05 Active case view, real time, survives restart | `CaseViewBuilder` (citizen view), Flutter `features/cases`, `core/realtime` | I `Internal_notes_and_timeline_never_reach_the_citizen`; S2 timeline; PC; PW case screen after SOS. Citizen-side live update not asserted by an automated test | 🟡 |
| CIT-06 Chat: text, voice, images, documents | `MessagingAppService`, `DocumentAppService`; Flutter `features/chat` | S2 (messages both ways), S9 (document upload/download); FL `api_client_test` (multipart send-media). Voice recording in the UI not covered by automated tests | 🟡 |
| CIT-07 Evacuation tracking | `EvacuationAppService`; Flutter `features/evacuation` | S3 (citizen view of segments/status). Flutter screen not covered by automated tests | 🟡 |
| CIT-08 Hospitals, embassies, trips, location prefs, inbox, FAQ, numbers, future feature | `ReferenceDataAppService` (PostGIS nearest), `EmbassyAppService`, `NotificationAppService`; Flutter `features/hospitals|embassies|trips|settings|notifications|content` | S2 nearby hospitals (distance, country); S1 notification inbox. Screens not covered by automated tests | 🟡 |
| CIT-09 Crash detection (simulated) | `CrashEventAppService`/`CrashEventManager`, `SimulatedCrashDetectionProvider`; Flutter `features/crash` | U `Crash_event_can_be_answered_only_once`, `Crash_detection_capability_is_reported_honestly_…`; S8. Flutter countdown screen not covered by automated tests | 🟡 |
| OPS-01 Dashboard with DB-derived KPIs | `DashboardAppService`; portal `features/operations` | PW KPI tiles; S6 governance counters. Charts/drill-down checked by exploratory run only | ✅ |
| OPS-02 Live inbox | portal `case-list`, `RealtimeEventHandlers`, `CaseHub` | I `Operations_receive_new_sos_in_real_time_and_other_citizens_do_not`; PW SOS row appears without reload | ✅ |
| OPS-03 Case workspace | portal `case-workspace` + tabs, `CaseViewBuilder` | PW workspace header/status/actions; S2 | ✅ |
| OPS-04 Case actions | `CaseOperationsAppService`, `CaseWorkflowManager`, portal `case-action-runner` | S2–S6; PW acknowledge + assign; NG `case-actions.spec` | ✅ |
| INS-01 Insurer scope and decisions | `PartnerCaseAppService` | I `Insurer_cannot_access_another_insurers_cases`; S2 (acknowledge/accept); PW insurer isolation | ✅ |
| INS-02 Assistance, hospital, treatment, evacuation, references | `PartnerCaseAppService`, `EvacuationAppService`, outbox enrichment | S2 (hospital via signed webhook, treatment), S3, S10 (external references) | ✅ |
| INS-03 GOP + demo PDF | `GuaranteeOfPayment`, `GopDocumentService` | U `Gop_requires_positive_amount_…`, `Gop_lifecycle`; S2 (`%PDF-` downloaded) | ✅ |
| INS-04 Configurable insurer allocation | setting `InsurerAllocationStrategy` (single / round-robin / weighted pool) applied when coverage is activated (`CoverageManager`) and as referral fallback (`ReferToInsurerAsync`); admin settings page | no dedicated automated test; default weighted pool exercised by S2/S3 referrals | 🟡 |
| EMB-01 Embassy scope, unidentified cases, consular records | `EmbassyAppService`; portal `features/embassy` | I `Embassy_is_limited_to_its_jurisdiction`, `Critical_cases_notify_the_embassy_with_jurisdiction`; S4 | ✅ |
| EMB-02 No medical docs / GOP / approvals for embassies | `CaseAccessPolicy`, permission matrix | I `Medical_documents_are_protected`; U `Medical_documents_are_restricted`; S9 | ✅ |
| EVA-01 14-step evacuation | `MedicalEvacuation` aggregate, `EvacuationAppService`; portal `features/evacuation` | U `Evacuation_is_strictly_ordered`, `Evacuation_approval_requires_clinical_and_financial_clearance`, `Evacuation_scheduling_requires_…`; S3 | ✅ |
| GOV-01 Executive dashboard | `DashboardAppService` (governance), portal `governance-dashboard` | S6; PW governance KPIs + SLA compliance | ✅ |
| GOV-02 CSV/PDF reports; no currency mixing without rates | `GovernanceAppService` CSV/PDF, exchange-rate admin | PW CSV (cases/sla/gop/exceptional), PDF download, audit export only for auditors. Currency rule: code review only | 🟡 |
| GOV-03 Exceptional coverage | `ExceptionalCoverageAppService`, `ExceptionalCoverageRequest` | U `Exceptional_request_cannot_be_approved_by_its_requester_…`; I `Only_insurers_issue_gops_and_only_approvers_decide_…`; S5 | ✅ |
| COV-01 Border events → coverage | `IntegrationWebhookController`, `InboundIntegrationService`, `CoverageManager` | I `Webhooks_require_a_valid_signature_and_duplicates_have_no_effect`; S1; PW simulator border event → new certificate active | ✅ |
| COV-02 Termination, duplicates, delays, active cases | `CoverageManager` | I `Return_to_kingdom_ends_coverage_but_keeps_active_cases_open_and_delayed_events_do_not_reactivate`; U `Coverage_effectiveness_window`; S1 duplicate | ✅ |
| WF-01 Six state machines with history | `CaseStateMachines`, `StateTransition` | U `StateMachineTests` (8 tests incl. `Every_state_of_every_machine_is_declared`) | ✅ |
| INT-01 Provider-independent adapters, failure modes | `Integrations.Abstractions`, `Integrations.Mock`, `mock-services` | I `Outbox_delivers_referral_exactly_once_…`, `Temporary_failures_are_retried_and_permanent_failures_dead_lettered_and_escalated`; S10 | ✅ |
| INT-02 Integration simulator UI | portal `features/simulator`, `SimulatorAppService` | PW simulator border event; S1–S10 use the simulator API | ✅ |
| INT-03 Outbox/inbox, dedup | `OutboxWriter`, `OutboxDispatcher`, `InboxMessage` | I (outbox/webhook tests); S10; PC (pending outbox drained after restart) | ✅ |
| SLA-01 SLA engine, escalation, acceleration | `SlaManager`, `SlaWorker`, escalations | U SLA tests; I `Unacknowledged_critical_case_breaches_sla_escalates_and_notifies_supervisors`; S6 | ✅ |
| NOT-01 Notifications, bilingual templates, local delivery inbox | `NotificationManager`, `NotificationDeliveryDispatcher`, mock gateway | U `Notification_templates_render_placeholders`; S1 (CoverageActivated), S6 (supervisor notified). Push/SMS/WhatsApp only simulated | ✅ |
| DOC-01 Validated uploads, protected download | `DocumentAppService` | U `Upload_content_must_match_declared_type`, `File_names_are_sanitised`; I `Medical_documents_are_protected`; S9 | ✅ |
| AUD-01 Audit with redaction | `AuditTrail`, `SensitiveDataDestructuringPolicy`, `Masking` | U `Personal_identifiers_are_masked`; S5 (audit trail); PW audit export restricted | ✅ |
| DEMO-01 Seed data volumes; demo-only reset | `DemoDataSeeder`, `ReferenceDataSeeder`, `DemoDataResetService`, `scripts/reset-demo` | database counts after seeding: 55 citizens, 3 insurers, 21 hospitals, 14 embassies, 6 transport providers, 63 cases (TEST_REPORT); reset refused outside demo mode (DbMigrator) | ✅ |

## Non-functional requirements

| Req | Implementation | Evidence | Status |
|---|---|---|---|
| NFR-01 SOS persisted ≤ 5 s | synchronous persistence before the reference is returned | LT: SOS p95 780 ms (20 users × 10 requests, 0 errors); I | ✅ |
| NFR-02 Real-time updates | SignalR `CaseHub` + Redis backplane | I real-time test; PW live inbox | ✅ |
| NFR-03 Persistence across restarts | PostgreSQL/MinIO volumes, persistent signing keys, outbox | PC (prepare → restart → verify) | ✅ |
| NFR-04 Security & isolation | see IAM-03/04, DOC-01, webhooks | U SecurityTests (13); I negative tests; S9; PW | ✅ |
| NFR-05 Bilingual RTL/LTR, responsive, accessible | portal i18n (en/ar parity), Flutter `l10n` (Arabic default) | NG key-parity test; FL RTL/LTR widget tests; PW Arabic switch → `dir=rtl`. No formal WCAG audit performed | 🟡 |
| NFR-06 Observability | Serilog JSON, correlation ids, OpenTelemetry, `/health/live` + `/health/ready` | PW health endpoints; `scripts/health-check`. OTLP export to a collector not verified (no collector in the stack) | 🟡 |
| NFR-07 Graceful degradation | retries/backoff, dead-letter + operations alert, offline map fallback, citizen offline queue | I failure-mode test; S10; PW offline SOS | ✅ |
| NFR-08 Docker Compose + scripts | `docker-compose.yml`, `scripts/*.ps1|.sh` | full `docker compose up --build -d` + health-check (TEST_REPORT) | ✅ |
| NFR-09 Pinned open-source dependencies | `Directory.Packages.props`, `package-lock.json`, `pubspec.lock`, pinned images | build reproducibility; no automated licence scan was run | 🟡 |
| NFR-10 Automated tests incl. negative authorisation | all suites above | TEST_REPORT | ✅ |
| NFR-11 Measured performance | `tests/load/load_test.py` | LT results in TEST_REPORT | ✅ |
| BRD-01 Configurable brand (`MAAKOM_BRAND`: maakum default, classic) across pages, portal, citizen app, PDFs ([BRANDING.md](BRANDING.md)) | `Domain.Shared/Branding`, `BrandingAppService`, `Pages/BrandHtml`, `maakom-pages.css`; portal `core/brand`, `_variables.scss`; Flutter `theme/app_theme.dart`, `config/brand_loader.dart`, `branding/` icon sets | U `BrandingTests`; I `Branding_is_public_and_server_pages_render_the_configured_brand`; NG `brand.spec`; FL `brand_test`; PW `brand.spec` run under both brands. Launcher icons only built/inspected | ✅ |
