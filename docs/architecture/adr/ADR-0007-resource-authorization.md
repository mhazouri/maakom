# ADR-0007 – Resource-level authorisation

**Status:** Accepted

## Decision
Every case query is filtered by `CaseAccessPolicy.Filter` and every action loads the case through `GetVisibleCaseAsync` /
`GetCaseForActionAsync`, using an `ActorScope` built server-side from the database (organisation membership, insurer, embassy
jurisdictions, citizen profile, explicit family-follow grants). Out-of-scope resources return **404** (no existence disclosure);
in-scope but not permitted actions return **403**. Timeline entries, notes and attachments carry a visibility level
(Citizen / Partner / Internal). Medical documents are additionally restricted (no embassy, system administrator or family follower access).
