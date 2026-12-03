# MA'AKOM – Frontend Integration Contract

Audience: developers of the Angular administrative portal (`web/maakom_portal`) and the Flutter citizen app (`mobile/maakom_flutter`).
The machine-readable contract is [`openapi.json`](openapi.json) (exported from Swagger; also live at `/swagger`).

## 1. Deployment topology (production-like, Docker)

Everything is served from **one origin** behind nginx at `http://localhost:8080`:

| Path | Served by |
|---|---|
| `/` | Evaluation landing page (API, demo mode only) |
| `/portal/` | Angular portal (static build, `--base-href /portal/`) |
| `/citizen/` | Flutter Web build (`--base-href /citizen/`) |
| `/simulator` | redirect → `/portal/simulator` |
| `/api/*`, `/connect/*`, `/Account/*`, `/.well-known/*`, `/signalr-hubs/*` (WebSocket), `/swagger`, `/health/*`, `/css/*`, `/fonts/*` | API |

Frontends must therefore default to **same-origin, relative URLs** (`apiBaseUrl = ''`, `authority = window.location.origin`).
Both apps load a runtime config file so the same build works in Docker and in local dev:
- Angular: `assets/config.json` → `{ "apiBaseUrl": "", "authority": "", "clientId": "Maakom_Portal" }` (empty = same origin)
- Flutter: `config.json` next to `index.html` (web) / compile-time `--dart-define=MAAKOM_API=...` (mobile)

### Local development (while the Docker stack is not used)
- API: `http://localhost:5080` (issuer `http://localhost:5080/`), mock external systems on `5090`.
- CORS is open for `http://localhost:4200` (Angular `ng serve`) and `http://localhost:5300` (Flutter web dev server).
- Registered redirect URIs include, for each origin `O` in {`http://localhost:8080`, `http://localhost:5080`, `http://localhost:4200`, `http://localhost:5300`}:
  - Portal client `Maakom_Portal`: `O/portal/`, `O/portal/auth/callback`, `O/`  (post-logout: `O/portal/`, `O/`)
  - Citizen client `Maakom_Citizen`: `O/citizen/auth.html`, `O/citizen/` and mobile `sa.maakom.demo://callback`
- The dev API may be restarted occasionally – retry on connection errors.

## 2. Authentication (OpenID Connect via OpenIddict)

- Discovery: `/.well-known/openid-configuration`. Authorization code flow **with PKCE (S256)**, public clients, no client secret.
- Scopes: `openid profile email roles offline_access Maakom` (the `Maakom` scope is required: it sets the API audience).
- Authorize: `/connect/authorize`; code exchange and refresh: the discovery document's token endpoint; logout: `/connect/endsession`
  (send the ID token hint and `post_logout_redirect_uri`).
- The login page is server-rendered by the API (`/Account/Login`), bilingual (`ui_locales=ar|en` is honoured). Citizens can sign in with
  username/password **or** "National ID (Nafath – simulated)".
- Send the `Authorization: Bearer …` header on every API call. APIs never use cookies (no CSRF header needed).
- Access credentials live 60 minutes; renew them with the refresh grant (scope `offline_access`).
- **Never** use the resource-owner password grant in UI code (the `Maakom_E2E` client exists only for automated tests).

Demo accounts (password shown on the landing page; in local dev it is `DevDemo#2026pass`):
`citizen.demo`, `citizen.france`, `citizen.family`, `citizen.uk`, `citizen.turkiye`, `citizen.thailand`,
`ops.officer`, `ops.officer2`, `ops.supervisor`, `evac.coordinator`, `medical.reviewer`, `insurer.gsi`, `insurer.gsi.supervisor`,
`insurer.nca`, `insurer.rst`, `assistance.gap`, `embassy.paris`, `embassy.london`, `embassy.ankara`, `governance`, `exceptional.approver`,
`auditor`, `sysadmin`.

## 3. API conventions

- JSON, camelCase. **Enums are strings** (e.g. `"InProgress"`, `"Critical"`). Dates are UTC ISO-8601 – render in the user's
  timezone and, for cases, also the incident country time zone (`localTimeZone`) and Riyadh operations time.
- Paging: `SkipCount`, `MaxResultCount` (≤ 500), `Sorting`; responses `{ totalCount, items }`.
- Errors (ABP): HTTP status + `{ "error": { "code": "Maakom:InvalidTransition", "message": "…localised…", "validationErrors": [...] } }`.
  `400` validation, `401` not signed in, `403` not allowed, `404` not found **or outside your scope**, `409` invalid state transition /
  concurrency conflict (reload and retry), `429` rate limited. Send `Accept-Language: ar` or `en` to get localised messages.
- **`allowedActions`** on `CaseDetailDto` lists what the caller may do now (UI hint – show only these buttons). The backend re-validates.
  Values: `acknowledge, assign, escalate, update, changePriority, contactCitizen, requestDocuments, updateLocation, addNote, verifyCoverage,
  setCoverageDecision, refer, notifyEmbassy, identifyPatient, requestExceptional, resolve, close, reopen, cancel, insurerAcknowledge,
  insurerAccept, insurerReject, requestInformation, assignAssistance, issueGop, rejectGop, updateExternalReference, selectHospital,
  recordHospitalResponse, updateTreatment, publishUpdate, requestGop, requestEvacuation, manageEvacuation, recordClearance,
  financialApproval, recordAssistance, message, uploadDocument`.
- Downloads (`/api/app/document/{id}/download`, `/api/app/partner-case/{gopId}/gop-pdf`, governance reports) return files; fetch them
  with the bearer header as a blob (never put credentials in URLs).
- File uploads use `multipart/form-data`: `POST /api/app/document/{caseId}/upload` with fields `File`, `Category`
  (`MedicalReport|Identity|Photo|VoiceRecording|Supporting|Other`), `Visibility` (`Citizen|Partner|Internal`), `Description`.
  Allowed: PDF, JPEG, PNG, WEBP, HEIC, WEBM/OGG/MP4/AAC/MP3/WAV audio; max 10 MB; content is sniffed server-side.
  Voice/photo chat messages: `POST /api/app/messaging/{caseId}/send-media` (fields `File`, `ConversationType`, `Type` = `Voice|Image|Document`, `Body`, `ClientMessageId`).

## 4. Real time (SignalR)

Hub URL: `/signalr-hubs/case` (WebSockets). Use the SignalR client's `accessTokenFactory` option – the client library then passes the
bearer credential as the standard query parameter for WebSocket connections. The server places each connection into groups based on its
role/organisation/jurisdiction. Payloads contain identifiers only – re-fetch through the API. Events:

| Event | Payload | Typical reaction |
|---|---|---|
| `caseChanged` | `{ caseId, referenceNumber, changeType, isNew, status, priority, countryCode, occurredAt }` | refresh inbox / open case; flash "new SOS" when `isNew` |
| `messagePosted` | `{ caseId, conversationId, conversationType, messageId, senderName }` | reload conversation |
| `messageStatus` | `{ caseId, conversationId, messageIds, status }` | update ticks |
| `notification` | `{ id, titleEn, titleAr, bodyEn, bodyAr, severity, caseId, link }` | toast + badge |
| `crashDetected` | `{ crashEventId, confirmationDeadline }` | citizen: show confirm/cancel countdown |
| `coverageChanged` | `{ coverageId, status }` | citizen: refresh insurance card |
| `slaChanged` | `{ caseId, referenceNumber, policyCode, status }` | operations: refresh SLA badges |

Client methods: `JoinCase(caseId)` / `LeaveCase(caseId)` (optional). Always use automatic reconnect and re-sync data after reconnecting.

## 5. Endpoint map by workspace (see openapi.json for DTOs)

**Common**: `GET /api/app/me` (roles, `grantedPermissions`, organisation, `primaryWorkspace` = citizen|operations|insurance|embassy|evacuation|governance|admin, `demoMode`),
`GET /api/app/notification`, `POST /api/app/notification/{id}/mark-read`, `POST /api/app/notification/mark-all-read`,
reference data `GET /api/app/reference-data/{countries|embassies|hospitals|nearby-hospitals|content|insurers|assistance-providers}`.

**Cases (all staff, scope-filtered)**: `GET /api/app/case` (filters: `Filter, Scope=active|closed|all, Status, Priority, CountryCode, InsuranceCompanyId,
CoverageStatus, ReferralStatus, GopStatus, EvacuationStatus, AssignedToMe, Unassigned, SlaBreached, EvacuationActive, From, To, Sorting=priority|reportedAt|updated`),
`GET /api/app/case/{id}` (CaseDetailDto), `/timeline`, `/notes`, `/transitions` (ops), `/audit` (supervisor/auditor), `/related`, `GET /api/app/case/officers`,
`POST /api/app/case` (manual case: operations or embassy; unidentified/unconscious supported),
messaging `GET /api/app/messaging/{caseId}/conversations`, `GET /api/app/messaging/{caseId}/messages?conversationType=`, `POST …/send`, `POST …/mark`,
documents `GET /api/app/document/{caseId}` (list), upload, download.

**Operations actions** `POST /api/app/case-operations/{id}/…`: `acknowledge`, `assign {officerUserId, reason}`, `escalate {reason}`,
`resolve-escalation {reason}` (id = escalation id), `PUT details`, `change-priority {priority, reason}`, `PUT location`, `record-citizen-contact {channel, summary, shareWithCitizen}`,
`request-documents {documents, fromCitizen}`, `note {text, visibility}`, `verify-coverage`, `set-coverage-decision {decision, reason}`,
`refer-to-insurer {insuranceCompanyId?}`, `notify-embassy`, `identify-patient {nationalId}`, `publish-update {textEn, textAr, visibility}`,
`resolve {summary}`, `close {reason}`, `reopen {reason}`, `cancel {reason}` (citizen owner may cancel own New/Acknowledged request).
Note: a case must be **assigned** before it can move to in-progress/resolved (Acknowledged → Assigned → InProgress → Resolved → Closed).

**Insurer / assistance / treatment / GOP** `/api/app/partner-case/{id}/…`: `acknowledge-referral`, `accept-referral {externalReference, note}`,
`reject-referral {reason}`, `request-information {information}`, `assign-assistance-provider {assistanceOrganizationId, externalReference}`,
`set-external-reference`, `select-hospital {hospitalId, notes, sendAdmissionRequest}`, `record-hospital-acceptance {ward, attendingPhysician, externalReference, notes}`,
`record-hospital-decline {reason}`, `PUT treatment-status {status, note}`, `request-gop {hospitalId?, requestedAmount, currency, coveredServices}`;
GOP id routes: `issue-gop {approvedAmount, currency, validityDays, coveredServices, externalReference}`, `mark-gop-under-review`, `reject-gop {reason}`,
`cancel-gop {reason}`, `GET {gopId}/gop-pdf`; register `GET /api/app/partner-case/gops`. Dashboard: `GET /api/app/dashboard/insurance`.

**Evacuation** `/api/app/evacuation/{caseId}/…`: `GET` (EvacuationDto), `request`, `start-medical-review`, `record-clearance` (medical.reviewer only),
`record-financial-approval` (insurer / exceptional approver), `assign-provider`, `confirm-receiving-hospital` (Saudi hospitals: `reference-data/hospitals?receivingInKingdom=true`),
`segment` (add), `PUT segment/{segmentId}`, `schedule`, `record-progress {milestone}` (PatientPickedUp, TransferredToDeparture, InTransit,
ArrivedInSaudiArabia, ReceivingHospitalHandover, Completed), `publish-update`, `cancel`; `GET /api/app/evacuation/board`, `GET /api/app/evacuation/providers`.

**Embassy**: `GET /api/app/embassy/dashboard`, `POST /api/app/embassy/{caseId}/record-assistance`, create cases with `POST /api/app/case` (country must be in jurisdiction).

**Exceptional coverage**: `POST /api/app/exceptional-coverage/{caseId}/submit`, `GET /api/app/exceptional-coverage`, `GET …/{id}`, `POST …/{id}/start-review`, `POST …/{id}/decide {approve, decisionReason, approvedAmount, financialAuthorizationReference, fundingSource}`.

**Dashboards & governance**: `GET /api/app/dashboard/operations`, `GET /api/app/dashboard/governance` (filters `From, To, CountryCode, InsuranceCompanyId, Priority, Status`),
`GET /api/app/governance/escalations`, `GET /api/app/governance/audit-trail`, `GET /api/app/governance/csv-report?type=cases|sla|gop|exceptional|audit`, `GET /api/app/governance/pdf-report`.

**Administration** `/api/app/admin/…`: organizations, users (create/update with roles + organization), permission-matrix, settings (incl. allocation strategy &
SLA acceleration), sla-policies, insurers, policies (+benefit/exclusion add/remove), templates, hospitals, exchange-rates, transport-providers.

**Integration simulator (demo only, sysadmin)** `/api/app/simulator/…`: `status`, `citizens`, `trigger-border-event`, `border-events`, `set-behavior`,
`simulate-insurer-response {caseId, action: acknowledge|accept|reject|issue-gop|reject-gop}`, `simulate-hospital-response {caseId, action: accept|decline|admit|treatment|discharge}`,
`simulate-evacuation-update {caseId, milestone}`, `trigger-crash {citizenId,…}`, `set-sla-acceleration?factor=`, `evaluate-sla-now`, `deliveries` (notification delivery inbox),
`integration-events`, `outbox`, `{id}/retry-outbox`, `reset-demo-data`.

**Citizen** `/api/app/citizen/…`: `profile` (GET/PUT), `dependent` (POST, `{id}` PUT/DELETE), `emergency-contact` (POST, `{id}` PUT/DELETE),
`set-location-preference {preference: OnEmergencyOnly|DuringActiveCase|Never}`, `set-crash-detection-consent {consent}`, `register-device`,
`insurance-card`, `policy` (benefits/exclusions), `trips`, `register-trip`, `my-cases`, `active-case`;
SOS `POST /api/app/case/sos` (`clientRequestId` UUID **required** – reuse it on retries; the server returns the same case with `wasDuplicateSubmission=true`);
crash `GET /api/app/crash-event/pending`, `POST /api/app/crash-event/{id}/confirm`, `POST …/{id}/cancel`.

## 6. Design system

Colours: primary `#124B3C`, secondary `#17654F`, emergency red `#C52F35`, background `#F5F7F6`, white `#FFFFFF`, warning `#C48520`.
Typography: IBM Plex Sans Arabic (Arabic) and IBM Plex Sans (Latin), self-hosted TTFs in `backend/src/Maakom.HttpApi.Host/wwwroot/fonts`
(copy into each app; no CDN). Brand mark: rounded square with the Arabic letter "م" on a primary→secondary gradient. Names: MA'AKOM / معكم,
taglines "معك أينما كنت" / "With you, wherever you are." Always display a demo banner (warning colour) stating the environment is a
demonstration with synthetic data. Never use official government logos or imply government endorsement.
