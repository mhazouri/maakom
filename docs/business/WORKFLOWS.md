# Business Workflows

All transitions are validated by the backend (`backend/src/Maakom.Domain/Cases/CaseStateMachines.cs`) and recorded with actor,
timestamp, reason and correlation id. Invalid transitions return HTTP 409 (`Maakom:InvalidTransition`).

## Emergency case

```mermaid
stateDiagram-v2
    [*] --> New : SOS / embassy / operations / confirmed crash
    New --> Acknowledged : acknowledge
    New --> Assigned : assign
    Acknowledged --> Assigned : assign
    Assigned --> InProgress : first operational action
    InProgress --> Resolved : resolve (summary)
    Resolved --> Closed : close
    Resolved --> InProgress : reopen (reason)
    Closed --> InProgress : reopen within 30 days (reason, supervisor)
    New --> Cancelled
    Acknowledged --> Cancelled
    Assigned --> Cancelled
    InProgress --> Cancelled
```
Citizens may cancel their own request while New/Acknowledged (accidental SOS). A case with an active evacuation cannot be closed.

## Coverage verification
```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Eligible
    Pending --> Ineligible
    Pending --> UnderReview
    UnderReview --> Eligible
    UnderReview --> Ineligible : exceptional request rejected
    UnderReview --> ExceptionalApproval : exceptional request approved
    Eligible --> UnderReview
    Ineligible --> UnderReview : exceptional request submitted
    Ineligible --> Eligible
```
Coverage is evaluated per incident against the coverage effective at the reported time (programme registry + insurer eligibility
service). It is a recommendation recorded by the officer; it never blocks emergency handling.

## Insurance referral
```mermaid
stateDiagram-v2
    [*] --> NotReferred
    NotReferred --> Referred : refer (outbox → insurer system)
    Referred --> Acknowledged
    Referred --> Accepted
    Referred --> Rejected
    Acknowledged --> Accepted
    Acknowledged --> Rejected
    Rejected --> Referred : refer again
```

## Guarantee of Payment
```mermaid
stateDiagram-v2
    [*] --> NotRequired
    NotRequired --> Requested
    Requested --> UnderReview
    Requested --> Approved
    UnderReview --> Approved
    Requested --> Rejected
    UnderReview --> Rejected
    Approved --> Issued : PDF generated, transmitted to hospital
    Issued --> Expired : validity ended (worker)
    Issued --> Cancelled
    Rejected --> Requested
    Expired --> Requested
```
Only the insurer the case is referred to can approve/issue; embassy officers have no GOP access.

## Treatment
```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> HospitalIdentified
    Pending --> Admitted : already admitted at registration
    HospitalIdentified --> Accepted : hospital accepts
    HospitalIdentified --> Pending : hospital declines
    Accepted --> Admitted
    Admitted --> UnderTreatment
    UnderTreatment --> Discharged
    Admitted --> Discharged
```
Treatment may progress while coverage/GOP decisions are pending.

## Medical evacuation (independent lifecycle, 14 milestones)
```mermaid
stateDiagram-v2
    [*] --> NotRequired
    NotRequired --> Requested : 1 evacuation requested
    Requested --> MedicalReview : 2 medical assessment
    MedicalReview --> Approved : 3 fit-to-fly (clinician) + 4 financial approval
    Approved --> Scheduled : 5 provider · 6 receiving KSA hospital · 7 planning · 8 segments
    Scheduled --> InTransit : 9 pickup · 10 transfer · 11 in transit
    InTransit --> Arrived : 12 arrival in Saudi Arabia
    Arrived --> Completed : 13 handover · 14 completed
    Requested --> Cancelled
    MedicalReview --> Cancelled
    Approved --> Cancelled
    Scheduled --> Cancelled
```
Fit-to-fly is recorded only by the `MedicalReviewer` role from a named clinician's assessment — the platform never decides it.

## Exceptional (ex-gratia) coverage
```mermaid
sequenceDiagram
    participant O as Operations officer
    participant P as Platform
    participant A as Exceptional coverage approver
    O->>P: verify coverage → Ineligible
    O->>P: submit request (reason, justification, amount, documents)
    P->>P: coverage → UnderReview, timeline, audit
    P-->>A: notification
    A->>P: start review
    A->>P: approve/reject (decision reason, approved amount, authorisation ref, funding source)
    Note over P: requester ≠ approver (segregation of duties)
    P->>P: coverage → ExceptionalApproval or Ineligible; notify officer; full audit trail
```
Funding model is a configurable setting ("Not defined – subject to future authorisation"); no automatic approval.

## Travel activation
```mermaid
sequenceDiagram
    participant B as Border control (simulated)
    participant P as Platform
    participant C as Citizen app
    B->>P: signed webhook {eventId, nationalId, Departure, country, time}
    P->>P: verify signature · inbox dedup · validate · order check
    alt in order
        P->>P: create TravelRecord · allocate insurer (single / round robin / weighted pool) · activate CitizenCoverage
        P->>P: outbox coverage.activated → insurer system
        P-->>C: notification + coverageChanged (card becomes Active)
    else delayed (older than processed event)
        P->>P: record historical trip, status OutOfOrder, no reactivation
    else duplicate
        P->>P: ignored (Duplicate)
    end
    B->>P: Arrival → close trip, terminate coverage after grace period; active cases stay open (timeline note)
```

## SLA & escalation
```mermaid
flowchart LR
    A[Case created] --> B[Start clocks: persistence 5s · critical ack 60s · non-critical ack 300s · initial contact 180s · referral 300s]
    B --> C{Event}
    C -->|acknowledge / assign| D[ack met]
    C -->|contact / message to citizen| E[contact met]
    C -->|refer| F[referral met · start insurer ack 600s]
    C -->|citizen-visible update| G[recurring update met → next iteration 1800s critical / 3600s regular]
    W[SLA worker every 2s] -->|warning threshold 75%| H[warn assigned officer]
    W -->|due passed| I[Breached · Escalation · supervisor (+insurer) notified · governance KPIs]
```
Targets are demonstration configuration (editable in administration). The simulator's acceleration factor divides targets
(e.g. ×60 → critical acknowledgement in 1 s) for evaluation only.
