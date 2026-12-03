# Integration Architecture

No real connectivity with any government system, insurer, hospital or messaging provider is claimed. Every integration is
implemented against a provider-independent contract (`backend/integrations/Maakom.Integrations.Abstractions/Providers.cs`) and
exercised against the simulated systems in `mock-services`.

## Contracts

| Interface | Purpose | Demonstration adapter |
|---|---|---|
| `IIdentityVerificationProvider` | National identity verification (future Nafath) | `MockIdentityAdapter` → mock-services `/api/identity/nafath/*` |
| `IBorderCrossingProvider` | Departure/arrival events (push webhook + pull reconciliation) | webhook `/api/integrations/webhooks/border-control`, `MockBorderCrossingAdapter` |
| `IInsuranceEligibilityProvider` | Eligibility check | `MockInsuranceAdapter` |
| `IInsuranceCaseProvider` | Coverage registration, case referral, GOP request | `MockInsuranceAdapter` |
| `IInternationalAssistanceProvider` | Assignment to assistance company | `MockAssistanceAdapter` |
| `IHospitalDirectoryProvider` | Admission request | `MockHospitalAdapter` |
| `IGuaranteeOfPaymentProvider` | GOP transmission to the hospital | `MockHospitalAdapter` |
| `IMedicalEvacuationProvider` | Evacuation mission request | `MockEvacuationAdapter` |
| `ISmsProvider`, `IWhatsAppProvider`, `IEmailProvider`, `IPushNotificationProvider` | External notifications (FCM/APNs adapters in production) | `Mock*Adapter` → simulated gateways (masked recipients only) |
| `ICrashDetectionProvider` | Device crash-detection capability and signal validation | `SimulatedCrashDetectionProvider` |
| `IExternalSystemSimulator` | Control plane of the simulator (demo only) | `MockExternalSystemSimulator` |

## Outcome model and retries

Adapters map responses to `IntegrationOutcome`:

| Response | Outcome | Platform behaviour |
|---|---|---|
| 2xx | Success | record external reference; mark outbox processed (exactly once via inbox) |
| 409 / 422 | Rejected (business refusal) | apply business consequence (e.g. referral rejected) |
| 408 / 429 / 5xx / timeout | TemporaryFailure | retry with backoff 5 s, 15 s, 45 s, 2 min, 5 min, 10 min |
| 400 / 401 / 403 / 404 | PermanentFailure | dead-letter, internal timeline entry, operations supervisors notified; retry button in simulator |

Every call carries `Idempotency-Key` (outbox message id) and `X-Correlation-Id`; the simulator returns the same external reference
for a replayed key.

## Inbound webhooks

`POST /api/integrations/webhooks/{border-control | insurers/{code} | hospitals/{code} | evacuation/{code} | gateways/{channel}}`

- Header `X-Maakom-Signature: t=<unix>,v1=<hex HMAC-SHA256(secret, "t.body")>`; tolerance 5 minutes (replay protection).
- Invalid signatures → 401 and an `IntegrationEvent` with status Rejected.
- `InboxMessage (source, eventId)` unique → duplicates return `{duplicate: true}` with no effect.
- An insurer/hospital system can only act on cases referred/assigned to it.

| Source | Event types |
|---|---|
| border-control | `Departure`, `Arrival` (BorderCrossingNotification) |
| insurers | `referral.acknowledged`, `referral.accepted`, `referral.rejected`, `gop.issued`, `gop.rejected` |
| hospitals | `admission.accepted`, `admission.declined`, `patient.admitted`, `treatment.started`, `patient.discharged` |
| evacuation | `evacuation.milestone` (PatientPickedUp … Completed) |
| gateways | `delivery` receipts (delivered / failed) |

## Simulator behaviours (configurable per provider)

`Success` · `Reject` · `Delay` (N seconds) · `TemporaryFailure` · `PermanentFailure` · `Manual`, plus auto-responses
(insurer: `acknowledge` / `acknowledge-accept`; hospitals: `accept`). Configure in the portal → Integration Simulator.

## Observability

`MkIntegrationEvents` stores every inbound/outbound interaction (provider, operation, status, attempts, HTTP status, latency,
redacted payload summary, external reference, correlation id) – visible in the simulator's integration log.

## Production adapters (future)

Replace `Maakom.Integrations.Mock` registrations with real adapters (mutual TLS / OAuth client credentials, private
connectivity) after formal onboarding with each counterpart; contracts and outbox semantics stay unchanged.
