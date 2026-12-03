# Product Requirements Document – MA'AKOM (معكم)

**Tagline:** معك أينما كنت · With you, wherever you are.
**Status:** demonstration of a proposed national programme – not an approved policy or an operational government service.

## 1. Problem
Saudi citizens facing a medical emergency abroad deal with fragmented actors (insurers, assistance companies, hospitals,
embassies, evacuation providers) and no single point of contact. Coordination is slow, opaque and costly; families lack visibility.

## 2. Vision
A unified national emergency insurance & medical evacuation platform: one SOS for the citizen, one national operations centre in
Riyadh that coordinates every partner, transparent status for the citizen and family, and data for governance.

## 3. Personas
| Persona | Goal | Application |
|---|---|---|
| Citizen abroad (and authorised family) | Get help fast, know what is happening, avoid upfront payment | Flutter app (Android/iOS/Web) |
| Operations officer / supervisor | Triage, coordinate, meet SLAs, escalate | Operations portal |
| Insurer / assistance officer | Decide coverage, issue GOP, organise care & evacuation | Insurance portal |
| Embassy / consular officer | Register cases (incl. unconscious citizens), follow jurisdiction cases | Embassy portal |
| Evacuation coordinator / medical reviewer | Plan repatriation; record clinical fit-to-fly | Evacuation workspace |
| Governance reviewer / exceptional approver / auditor | Oversight, ex-gratia decisions, reports, audit | Governance portal |
| System administrator | Users, organisations, policies, SLA, simulator | Administration portal |

## 4. Scope (MVP)
In scope: unplanned medical emergencies, hospitalisation, medical evacuation/transport, repatriation, direct settlement through GOP,
coverage activation on departure, exceptional coverage workflow, SLA management, notifications, governance reporting, integration
simulator. Out of scope: planned treatment, real payments, optional extra travel insurance (shown as a future feature), real
integrations with government/insurer systems, production-grade crash detection.

## 5. Key user journeys
1. Coverage auto-activates when the citizen departs KSA; the digital card turns Active.
2. Citizen presses SOS (works offline; never blocked by coverage) → operations receive it live → acknowledge, assign, contact,
   verify coverage, refer to insurer → hospital selection & acceptance → GOP → treatment → resolution → closure.
3. Medical evacuation with clinical clearance, financial approval, provider, receiving KSA hospital, multi-segment transport.
4. Embassy registers an unconscious/unidentified citizen; operations identify and process the case.
5. Ineligible coverage → exceptional (ex-gratia) request → authorised decision with audit trail.
6. SLA breach → automatic escalation → supervisor notified → governance dashboard.
7. Simulated crash detection → citizen confirms/cancels.

## 6. Success criteria (demonstration targets)
SOS persisted < 5 s (p95 measured 0.78 s under 20 concurrent users); real-time inbox update without refresh; zero cross-tenant data
access in negative tests; all 10 mandatory scenarios executable end-to-end by the committee with only Docker installed.

## 7. Principles
Emergency first (coverage never blocks help) · human decisions for clinical and financial matters · privacy by design (no continuous
tracking, explicit revocable consents) · bilingual (Arabic default for citizens) · honesty (synthetic data and simulations clearly
labelled) · configurability of policy, SLA, allocation and funding.

## 8. Non-goals / constraints
No commercial licences; local evaluation via Docker Compose; no Kubernetes/Kafka/microservices; no claims of approval, compliance
or production readiness.
