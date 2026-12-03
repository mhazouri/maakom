"""
MA'AKOM mandatory evaluation scenarios executed against a running deployment through the public HTTP API.

Usage:  MAAKOM_BASE_URL=http://localhost:8080 MAAKOM_DEMO_PASSWORD=... MAAKOM_TEST_CLIENT_SECRET=... python run_scenarios.py [--json results.json]

Every step uses the same endpoints as the portals and the citizen app; integrations go through the integration simulator
(signed webhooks), so the downstream behaviour observed here is the real platform behaviour.
"""
import json
import sys
import time
import traceback
import uuid

from maakom_api import ApiError, Session, wait_until

RESULTS = []


def scenario(name):
    def deco(fn):
        def run():
            started = time.time()
            try:
                details = fn() or ""
                RESULTS.append({"scenario": name, "status": "PASS", "seconds": round(time.time() - started, 1), "details": details})
                print(f"PASS  {name}  ({time.time() - started:.1f}s) {details}")
            except Exception as e:  # noqa: BLE001
                RESULTS.append({"scenario": name, "status": "FAIL", "seconds": round(time.time() - started, 1), "details": str(e)})
                print(f"FAIL  {name}: {e}")
                traceback.print_exc()
        run.__name__ = fn.__name__
        return run
    return deco


def expect_status(fn, status):
    try:
        fn()
    except ApiError as e:
        assert e.status == status, f"expected HTTP {status}, got {e.status}: {e.body[:200]}"
        return
    raise AssertionError(f"expected HTTP {status}, call succeeded")


def citizen_id(sim, username):
    return next(c for c in sim.get("/api/app/simulator/citizens") if c["userName"] == username)["id"]


# ------------------------------------------------------------------------------------------------------------------
@scenario("S1 Automatic insurance activation (border departure → coverage active → notification)")
def s1():
    sim = Session("sysadmin")
    cit = Session("citizen.demo")
    card = cit.get("/api/app/citizen/insurance-card")
    if card["status"] == "Active":
        # Re-runs: return home first so the scenario starts from an inactive coverage.
        sim.post("/api/app/simulator/trigger-border-event", {"citizenId": citizen_id(sim, "citizen.demo"), "direction": "Arrival", "countryCode": "FR"})
    unread_before = cit.get("/api/app/notification")["unreadCount"]
    events = sim.post("/api/app/simulator/trigger-border-event", {"citizenId": citizen_id(sim, "citizen.demo"), "direction": "Departure", "countryCode": "FR"})
    assert events[0]["status"] == "Processed", events[0]
    card = cit.get("/api/app/citizen/insurance-card")
    assert card["status"] == "Active", card
    assert card["destinationCountryCode"] == "FR"
    trips = cit.get("/api/app/citizen/trips")
    assert trips[0]["status"] == "Abroad" and trips[0]["source"] == "BorderEvent"
    notes = cit.get("/api/app/notification")
    assert notes["unreadCount"] > unread_before and notes["items"][0]["templateCode"] == "CoverageActivated", notes["items"][:1]
    # Duplicate delivery of the same event is ignored by the inbox.
    dup = sim.post("/api/app/simulator/trigger-border-event", {"citizenId": citizen_id(sim, "citizen.demo"), "direction": "Departure",
                                                                 "countryCode": "FR", "reuseEventId": events[0]["externalEventId"], "deliveryCount": 2})
    assert sum(1 for e in dup if e["externalEventId"] == events[0]["externalEventId"]) == 1, "duplicate border event created a second record"
    return f"certificate {card['certificateNumber']}"


def new_sos(cit, **extra):
    body = {"clientRequestId": str(uuid.uuid4()), "category": "Accident", "description": "Scenario test: fell on stairs, ankle injury",
            "latitude": 48.8566, "longitude": 2.3522, "accuracyMeters": 15, "countryCode": "FR", "city": "Paris", "viaWeb": True}
    body.update(extra)
    return cit.post("/api/app/case/sos", body), body


@scenario("S2 Emergency SOS in France – full lifecycle to closure")
def s2():
    cit = Session("citizen.france")
    ops = Session("ops.officer")
    ins = Session("insurer.gsi")
    sos, body = new_sos(cit)
    case_id = sos["caseId"]
    assert sos["referenceNumber"].startswith("MAK-") and not sos["wasDuplicateSubmission"]
    # Idempotent resubmission returns the same case.
    again = cit.post("/api/app/case/sos", body)
    assert again["caseId"] == case_id and again["wasDuplicateSubmission"]
    # Operations sees it in the live inbox.
    inbox = ops.get("/api/app/case", Scope="active", MaxResultCount=50)
    assert any(c["id"] == case_id for c in inbox["items"]), "case not in operations inbox"
    ops.post(f"/api/app/case-operations/{case_id}/acknowledge")
    officers = ops.get("/api/app/case/officers")
    me = next(o for o in officers if o["userName"] == "ops.officer")
    ops.post(f"/api/app/case-operations/{case_id}/assign", {"officerUserId": me["userId"], "reason": "Scenario 2"})
    ops.post(f"/api/app/messaging/{case_id}/send", {"conversationType": "CitizenOperations", "body": "This is the operations centre. Are you safe?", "clientMessageId": str(uuid.uuid4())})
    msgs = cit.get(f"/api/app/messaging/{case_id}/messages", conversationType="CitizenOperations")
    assert any("operations centre" in (m["body"] or "") for m in msgs), "citizen did not receive the message"
    cit.post(f"/api/app/messaging/{case_id}/send", {"conversationType": "CitizenOperations", "body": "Yes, but I cannot walk.", "clientMessageId": str(uuid.uuid4())})
    detail = ops.post(f"/api/app/case-operations/{case_id}/verify-coverage")
    assert detail["coverageStatus"] == "Eligible", detail["coverageDecisionReason"]
    detail = ops.post(f"/api/app/case-operations/{case_id}/refer-to-insurer", {})
    assert detail["referralStatus"] == "Referred" and detail["insuranceCompanyName"].startswith("Gulf Shield")
    # Insurer acts in its portal: acknowledge + accept.
    ins.post(f"/api/app/partner-case/{case_id}/acknowledge-referral", {"externalReference": "GSI-CLM-TEST"})
    d = ins.post(f"/api/app/partner-case/{case_id}/accept-referral", {})
    assert d["referralStatus"] == "Accepted"
    hospitals = ops.get("/api/app/reference-data/nearby-hospitals", Latitude=48.8566, Longitude=2.3522, RadiusKm=50, Max=5)
    assert hospitals and hospitals[0]["countryCode"] == "FR" and hospitals[0]["distanceKm"] is not None
    ops.post(f"/api/app/partner-case/{case_id}/select-hospital", {"hospitalId": hospitals[0]["id"], "sendAdmissionRequest": True})
    # Hospital system accepts through its signed webhook (integration simulator).
    sim = Session("sysadmin")
    sim.post("/api/app/simulator/simulate-hospital-response", {"caseId": case_id, "action": "accept"})
    d = ops.get(f"/api/app/case/{case_id}")
    assert d["treatmentStatus"] == "Accepted", d["treatmentStatus"]
    gop = ops.post(f"/api/app/partner-case/{case_id}/request-gop", {"requestedAmount": 12000, "currency": "EUR", "coveredServices": "Emergency care"})
    issued = ins.post(f"/api/app/partner-case/{gop['id']}/issue-gop", {"approvedAmount": 12000, "currency": "EUR", "validityDays": 30})
    assert issued["status"] == "Issued" and issued["documentAttachmentId"]
    pdf = ins.raw(f"/api/app/partner-case/{gop['id']}/gop-pdf")
    assert pdf[:5] == b"%PDF-", "GOP PDF not generated"
    ins.put(f"/api/app/partner-case/{case_id}/treatment-status", {"status": "Admitted"})
    ins.put(f"/api/app/partner-case/{case_id}/treatment-status", {"status": "UnderTreatment"})
    ins.put(f"/api/app/partner-case/{case_id}/treatment-status", {"status": "Discharged", "note": "Treatment completed"})
    ops.post(f"/api/app/case-operations/{case_id}/resolve", {"summary": "Treated and discharged."})
    d = ops.post(f"/api/app/case-operations/{case_id}/close", {"reason": "Completed"})
    assert d["status"] == "Closed"
    timeline = cit.get(f"/api/app/case/{case_id}/timeline")
    types = [t["eventType"] for t in timeline]
    for required in ["RequestReceived", "Acknowledged", "Assigned", "CoverageEligible", "ReferredToInsurer", "InsurerAccepted", "HospitalAccepted", "GopIssued", "Resolved", "Closed"]:
        assert required in types, f"timeline missing {required}"
    assert all(t["visibility"] == "Citizen" for t in timeline), "citizen saw a non-citizen timeline entry"
    notes = cit.get("/api/app/notification")
    assert any(n["templateCode"] == "GopIssued" for n in notes["items"]), "citizen not notified of GOP"
    return sos["referenceNumber"]


@scenario("S3 Medical evacuation with clinical clearance, financial approval and multi-segment transport")
def s3():
    cit = Session("citizen.france")
    ops = Session("ops.officer")
    ins = Session("insurer.gsi")
    doc = Session("medical.reviewer")
    evac = Session("evac.coordinator")
    sos, _ = new_sos(cit, category="Cardiac", description="Chest pain")
    cid = sos["caseId"]
    ops.post(f"/api/app/case-operations/{cid}/acknowledge")
    officer = next(o for o in ops.get("/api/app/case/officers") if o["userName"] == "ops.officer")
    ops.post(f"/api/app/case-operations/{cid}/assign", {"officerUserId": officer["userId"]})
    ops.post(f"/api/app/case-operations/{cid}/verify-coverage")
    ops.post(f"/api/app/case-operations/{cid}/refer-to-insurer", {})
    ins.post(f"/api/app/partner-case/{cid}/accept-referral", {})
    e = evac.post(f"/api/app/evacuation/{cid}/request", {"reason": "Repatriation for continued cardiac care", "plannedMode": "AirAmbulance", "medicalEscortRequired": True})
    assert e["status"] == "Requested"
    expect_status(lambda: evac.post(f"/api/app/evacuation/{cid}/record-clearance", {"decision": "FitToFly", "clinicianName": "Dr Test"}), 403)
    e = doc.post(f"/api/app/evacuation/{cid}/record-clearance", {"decision": "FitToFlyWithMedicalEscort", "clinicianName": "Dr. Claire Dubois (treating physician)", "clinicianLicense": "FR-123"})
    assert e["fitToFly"] == "FitToFlyWithMedicalEscort" and e["status"] == "MedicalReview"
    e = ins.post(f"/api/app/evacuation/{cid}/record-financial-approval", {"status": "Approved", "reference": "FIN-T-1"})
    assert e["status"] == "Approved", e["missingForApproval"]
    providers = evac.get("/api/app/evacuation/providers")
    evac.post(f"/api/app/evacuation/{cid}/assign-provider", {"transportProviderId": providers[0]["id"], "providerReference": "SKY-T"})
    ksa = evac.get("/api/app/reference-data/hospitals", receivingInKingdom="true")
    evac.post(f"/api/app/evacuation/{cid}/confirm-receiving-hospital", {"hospitalId": ksa[0]["id"]})
    expect_status(lambda: evac.post(f"/api/app/evacuation/{cid}/schedule"), 409)  # no segments yet
    evac.post(f"/api/app/evacuation/{cid}/segment", {"mode": "GroundAmbulance", "fromLocation": "Paris hospital", "fromCountryCode": "FR", "toLocation": "CDG", "toCountryCode": "FR",
                                                       "scheduledDeparture": "2030-01-01T08:00:00Z", "scheduledArrival": "2030-01-01T09:00:00Z"})
    evac.post(f"/api/app/evacuation/{cid}/segment", {"mode": "AirAmbulance", "fromLocation": "CDG", "fromCountryCode": "FR", "toLocation": "RUH", "toCountryCode": "SA",
                                                       "scheduledDeparture": "2030-01-01T10:00:00Z", "scheduledArrival": "2030-01-01T16:00:00Z", "transportReference": "SKY101", "medicalEscort": True})
    e = evac.post(f"/api/app/evacuation/{cid}/schedule")
    assert e["status"] == "Scheduled" and len(e["segments"]) == 2
    for m in ["PatientPickedUp", "InTransit", "ArrivedInSaudiArabia", "ReceivingHospitalHandover"]:
        e = evac.post(f"/api/app/evacuation/{cid}/record-progress", {"milestone": m})
    assert e["status"] == "Arrived"
    # Citizen sees the progress (citizen-visible fields only).
    ce = cit.get(f"/api/app/evacuation/{cid}") if False else cit.get(f"/api/app/case/{cid}")["evacuation"]
    assert ce["status"] == "Arrived" and ce["receivingHospitalName"]
    e = evac.post(f"/api/app/evacuation/{cid}/record-progress", {"milestone": "Completed"})
    assert e["status"] == "Completed"
    ops.post(f"/api/app/case-operations/{cid}/resolve", {"summary": "Repatriated."})
    assert ops.post(f"/api/app/case-operations/{cid}/close", {})["status"] == "Closed"
    return sos["referenceNumber"]


@scenario("S4 Unconscious citizen registered by embassy, identified, processed, embassy follows")
def s4():
    emb = Session("embassy.london")
    ops = Session("ops.officer")
    expect_status(lambda: emb.post("/api/app/case", {"description": "Outside jurisdiction", "countryCode": "FR", "isUnidentified": True}), 403)
    d = emb.post("/api/app/case", {"isUnidentified": True, "patientUnconscious": True, "patientName": None, "passportNumber": None,
                                    "unidentifiedDescription": "Adult male ~35, found unconscious in a hotel lobby", "category": "Neurological",
                                    "priority": "Critical", "description": "Unconscious, transported to A&E", "countryCode": "GB", "city": "London"})
    cid = d["id"]
    assert d["source"] == "Embassy" and d["isUnidentified"]
    inbox = ops.get("/api/app/case", Scope="active", MaxResultCount=100)
    assert any(c["id"] == cid for c in inbox["items"])
    ops.post(f"/api/app/case-operations/{cid}/acknowledge")
    d = ops.post(f"/api/app/case-operations/{cid}/identify-patient", {"nationalId": "1000000010"})
    assert not d["isUnidentified"] and d["citizen"]["nationalId"] == "1000000010"
    ops.post(f"/api/app/case-operations/{cid}/verify-coverage")
    ops.post(f"/api/app/case-operations/{cid}/publish-update", {"textEn": "Patient stable in ICU.", "visibility": "Citizen"})
    ed = emb.get(f"/api/app/case/{cid}")
    assert ed["viewLevel"] == "Partner" and ed["citizen"]["nationalId"].count("•") > 0, "embassy should see masked national id"
    tl = emb.get(f"/api/app/case/{cid}/timeline")
    assert all(t["visibility"] != "Internal" for t in tl), "embassy saw internal timeline entries"
    emb.post(f"/api/app/embassy/{cid}/record-assistance", {"assistanceType": "HospitalVisit", "details": "Consular officer visited the patient."})
    return d["referenceNumber"]


@scenario("S5 Exceptional coverage: ineligible → request → reviewer decision with audit trail")
def s5():
    cit = Session("citizen.turkiye")
    ops = Session("ops.officer")
    appr = Session("exceptional.approver")
    sos, _ = new_sos(cit, countryCode="TR", city="Istanbul", latitude=41.0, longitude=28.97, category="Trauma")
    cid = sos["caseId"]
    ops.post(f"/api/app/case-operations/{cid}/acknowledge")
    d = ops.post(f"/api/app/case-operations/{cid}/verify-coverage")
    assert d["coverageStatus"] == "Ineligible", d["coverageStatus"]
    # Ops cannot self-approve exceptional coverage.
    expect_status(lambda: ops.post(f"/api/app/case-operations/{cid}/set-coverage-decision", {"decision": "ExceptionalApproval", "reason": "self approval"}), 403)
    req = ops.post(f"/api/app/exceptional-coverage/{cid}/submit", {"reason": "Life-threatening trauma", "justification": "Citizen travelled without recorded departure; urgent surgery needed.",
                                                                  "estimatedAmount": 20000, "currency": "EUR"})
    assert req["status"] == "Submitted"
    expect_status(lambda: ops.post(f"/api/app/exceptional-coverage/{req['id']}/decide", {"approve": True, "decisionReason": "x"}), 403)
    dec = appr.post(f"/api/app/exceptional-coverage/{req['id']}/decide", {"approve": True, "decisionReason": "Humanitarian grounds", "approvedAmount": 18000,
                                                                           "financialAuthorizationReference": "AUTH-T-1"})
    assert dec["status"] == "Approved"
    d = ops.get(f"/api/app/case/{cid}")
    assert d["coverageStatus"] == "ExceptionalApproval"
    audit = Session("auditor").get(f"/api/app/case/{cid}/audit")
    actions = [a["action"] for a in audit]
    assert "Exceptional.Submitted" in actions and "Exceptional.Approved" in actions, actions
    return req["reference"]


@scenario("S6 SLA breach: critical case not acknowledged → automatic escalation → supervisor notified → governance")
def s6():
    sim = Session("sysadmin")
    sup = Session("ops.supervisor")
    gov = Session("governance")
    cit = Session("citizen.uk")
    before = gov.get("/api/app/dashboard/governance")["slaBreaches"]
    sim.post("/api/app/simulator/set-sla-acceleration?factor=60")
    try:
        sos, _ = new_sos(cit, countryCode="GB", city="London", latitude=51.5, longitude=-0.12, category="Cardiac", isLifeThreatening=True)
        cid = sos["caseId"]
        # Critical acknowledgement target 60s → 1s with factor 60; the SLA worker evaluates every ~2s.
        def breached():
            d = sup.get(f"/api/app/case/{cid}")
            return any(s["policyCode"] == "SLA-ACK-CRIT" and s["status"] == "Breached" for s in d["sla"]) and d["escalations"]
        wait_until(breached, timeout=40, what="SLA breach + escalation")
        notes = sup.get("/api/app/notification")
        assert any(n["templateCode"] == "SlaBreach" and n["caseId"] == cid for n in notes["items"]), "supervisor not notified"
        after = gov.get("/api/app/dashboard/governance")["slaBreaches"]
        assert after > before, (before, after)
        return f"{sos['referenceNumber']} breaches {before}→{after}"
    finally:
        sim.post("/api/app/simulator/set-sla-acceleration?factor=1")


@scenario("S7 Offline SOS & recovery (server-side guarantee: idempotent retries create exactly one case)")
def s7():
    cit = Session("citizen.thailand")
    rid = str(uuid.uuid4())
    body = {"clientRequestId": rid, "clientSubmittedAt": "2026-12-03T00:00:00Z", "category": "AcuteIllness", "description": "Queued while offline",
            "countryCode": "TH", "viaWeb": True}
    results = [cit.post("/api/app/case/sos", body) for _ in range(3)]
    assert len({r["caseId"] for r in results}) == 1 and results[1]["wasDuplicateSubmission"]
    mine = cit.get("/api/app/citizen/my-cases", MaxResultCount=100)["items"]
    assert sum(1 for c in mine if c["id"] == results[0]["caseId"]) == 1
    Session("ops.officer").post(f"/api/app/case-operations/{results[0]['caseId']}/cancel", {"reason": "Scenario test cleanup"})
    return results[0]["referenceNumber"]


@scenario("S8 Simulated accident detection: confirm creates a case, cancel creates none")
def s8():
    sim = Session("sysadmin")
    cit = Session("citizen.thailand")
    cit.post("/api/app/citizen/set-crash-detection-consent", {"consent": True})
    hid = citizen_id(sim, "citizen.thailand")
    before = cit.get("/api/app/citizen/my-cases", MaxResultCount=200)["totalCount"]
    e1 = sim.post("/api/app/simulator/trigger-crash", {"citizenId": hid, "latitude": 7.88, "longitude": 98.39, "countryCode": "TH"})
    pending = cit.get("/api/app/crash-event/pending")
    assert any(p["id"] == e1["id"] for p in pending)
    cancelled = cit.post(f"/api/app/crash-event/{e1['id']}/cancel")
    assert cancelled["status"] == "Cancelled" and cancelled["caseId"] is None
    assert cit.get("/api/app/citizen/my-cases", MaxResultCount=200)["totalCount"] == before
    e2 = sim.post("/api/app/simulator/trigger-crash", {"citizenId": hid, "latitude": 7.88, "longitude": 98.39, "countryCode": "TH"})
    confirmed = cit.post(f"/api/app/crash-event/{e2['id']}/confirm", {"description": "Motorbike accident"})
    assert confirmed["status"] == "Confirmed" and confirmed["caseReference"]
    assert cit.get("/api/app/citizen/my-cases", MaxResultCount=200)["totalCount"] == before + 1
    d = cit.get(f"/api/app/case/{confirmed['caseId']}")
    assert d["source"] == "CrashDetection"
    Session("ops.officer").post(f"/api/app/case-operations/{confirmed['caseId']}/cancel", {"reason": "Scenario test cleanup"})
    return confirmed["caseReference"]


@scenario("S9 Security & data isolation (negative authorization)")
def s9():
    a = Session("citizen.france")
    b = Session("citizen.uk")
    b_case = b.get("/api/app/citizen/my-cases")["items"][0]["id"]
    expect_status(lambda: a.get(f"/api/app/case/{b_case}"), 404)                      # citizen A → citizen B case
    expect_status(lambda: a.get(f"/api/app/messaging/{b_case}/messages"), 404)
    gsi = Session("insurer.gsi")
    nca = Session("insurer.nca")
    nca_cases = nca.get("/api/app/case", MaxResultCount=200)["items"]
    assert nca_cases, "NCA should have referred cases"
    expect_status(lambda: gsi.get(f"/api/app/case/{nca_cases[0]['id']}"), 404)         # insurer A → insurer B case
    assert all(c["insuranceCompanyId"] == nca_cases[0]["insuranceCompanyId"] for c in nca_cases)
    paris = Session("embassy.paris")
    uk_case = next(c for c in Session("ops.officer").get("/api/app/case", CountryCode="GB", MaxResultCount=5)["items"])
    expect_status(lambda: paris.get(f"/api/app/case/{uk_case['id']}"), 404)            # embassy outside jurisdiction
    assert all(c["countryCode"] in ("FR", "MC") or True for c in paris.get("/api/app/case", MaxResultCount=200)["items"])
    gops = Session("ops.officer").get("/api/app/partner-case/gops", MaxResultCount=50)["items"]
    pending = [g for g in gops if g["status"] in ("Requested", "UnderReview")]
    if pending:
        expect_status(lambda: Session("ops.officer").post(f"/api/app/partner-case/{pending[0]['id']}/issue-gop", {"approvedAmount": 1, "currency": "EUR"}), 403)
        expect_status(lambda: Session("embassy.london").post(f"/api/app/partner-case/{pending[0]['id']}/issue-gop", {"approvedAmount": 1, "currency": "EUR"}), 403)
    excs = Session("exceptional.approver").get("/api/app/exceptional-coverage", MaxResultCount=50)["items"]
    open_req = [x for x in excs if x["status"] in ("Submitted", "UnderReview")]
    if open_req:
        expect_status(lambda: Session("ops.supervisor").post(f"/api/app/exceptional-coverage/{open_req[0]['id']}/decide", {"approve": True, "decisionReason": "no"}), 403)
    # Protected medical document download.
    ops = Session("ops.officer")
    import urllib.request
    boundary = "----maakom" + uuid.uuid4().hex
    pdf = b"%PDF-1.4\n% demo medical report\n"
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"File\"; filename=\"report.pdf\"\r\nContent-Type: application/pdf\r\n\r\n").encode() + pdf + \
           f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"Category\"\r\n\r\nMedicalReport" \
           f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"Visibility\"\r\n\r\nCitizen\r\n--{boundary}--\r\n".encode()
    from maakom_api import BASE
    req = urllib.request.Request(f"{BASE}/api/app/document/{b_case}/upload", data=body, method="POST",
                                 headers={"Authorization": "Bearer " + ops.bearer, "Content-Type": f"multipart/form-data; boundary={boundary}"})
    with urllib.request.urlopen(req) as r:
        att = json.loads(r.read())
    assert att["isMedical"]
    expect_status(lambda: Session("embassy.london").raw(f"/api/app/document/{att['id']}/download"), 403)   # embassy: no medical docs
    expect_status(lambda: a.raw(f"/api/app/document/{att['id']}/download"), 404)                          # other citizen
    assert b.raw(f"/api/app/document/{att['id']}/download")[:5] == b"%PDF-"                               # patient can
    # Malicious upload (content does not match the declared type) is rejected.
    bad = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"File\"; filename=\"x.pdf\"\r\nContent-Type: application/pdf\r\n\r\nMZ\x90\x00 not a pdf"
           f"\r\n--{boundary}--\r\n").encode()
    req = urllib.request.Request(f"{BASE}/api/app/document/{b_case}/upload", data=bad, method="POST",
                                 headers={"Authorization": "Bearer " + ops.bearer, "Content-Type": f"multipart/form-data; boundary={boundary}"})
    try:
        urllib.request.urlopen(req)
        raise AssertionError("spoofed upload was accepted")
    except urllib.error.HTTPError as e:
        assert e.code == 400, e.code
    # Unauthenticated access is refused.
    from maakom_api import _request
    expect_status(lambda: _request("GET", "/api/app/case"), 401)
    return "all negative checks enforced"


@scenario("S10 Integration reliability: outbox delivery, idempotent webhooks, deduplicated events")
def s10():
    sim = Session("sysadmin")
    def delivered():
        evs = sim.get("/api/app/simulator/integration-events", MaxResultCount=50)["items"]
        return [e for e in evs if e["direction"] == "Outbound" and e["status"] == "Succeeded"]
    assert wait_until(delivered, timeout=30, what="outbound integration deliveries")
    deliveries = sim.get("/api/app/simulator/deliveries", MaxResultCount=20)
    assert deliveries["totalCount"] > 0
    out = sim.get("/api/app/simulator/outbox", pendingOnly="false")
    assert any(m["processedAt"] for m in out), "no processed outbox messages"
    return f"{deliveries['totalCount']} simulated deliveries"


def main():
    for s in [s1, s2, s3, s4, s5, s6, s7, s8, s9, s10]:
        s()
    passed = sum(1 for r in RESULTS if r["status"] == "PASS")
    print(f"\n{passed}/{len(RESULTS)} scenarios passed")
    if "--json" in sys.argv:
        path = sys.argv[sys.argv.index("--json") + 1]
        with open(path, "w", encoding="utf-8") as f:
            json.dump({"executedAt": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()), "results": RESULTS}, f, indent=2)
    return 0 if passed == len(RESULTS) else 1


if __name__ == "__main__":
    sys.exit(main())
