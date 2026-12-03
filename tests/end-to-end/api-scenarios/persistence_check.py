"""
Scenario 10 – Persistence and recovery.

  python persistence_check.py prepare   # creates a case with messages, a document and timeline entries; saves ids to state.json
  (restart containers, e.g.  docker compose restart api worker postgres redis minio)
  python persistence_check.py verify    # verifies everything survived, credentials issued before the restart still work,
                                        # pending background work completed and a re-delivered integration event is ignored
"""
import json
import sys
import time
import urllib.request
import uuid

from maakom_api import BASE, ApiError, Session, wait_until

STATE = "persistence_state.json"


def upload_pdf(session, case_id):
    boundary = "----maakom" + uuid.uuid4().hex
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"File\"; filename=\"discharge-summary.pdf\"\r\n"
            f"Content-Type: application/pdf\r\n\r\n").encode() + b"%PDF-1.4\n% persistence test\n" + \
           (f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"Category\"\r\n\r\nMedicalReport"
            f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"Visibility\"\r\n\r\nCitizen\r\n--{boundary}--\r\n").encode()
    req = urllib.request.Request(f"{BASE}/api/app/document/{case_id}/upload", data=body, method="POST",
                                 headers={"Authorization": "Bearer " + session.bearer, "Content-Type": f"multipart/form-data; boundary={boundary}"})
    with urllib.request.urlopen(req) as r:
        return json.loads(r.read())["id"]


def prepare():
    cit = Session("citizen.france")
    ops = Session("ops.officer")
    sim = Session("sysadmin")
    sos = cit.post("/api/app/case/sos", {"clientRequestId": str(uuid.uuid4()), "category": "Trauma", "countryCode": "FR",
                                         "description": "Persistence test", "latitude": 48.85, "longitude": 2.35})
    cid = sos["caseId"]
    ops.post(f"/api/app/case-operations/{cid}/acknowledge")
    me = next(o for o in ops.get("/api/app/case/officers") if o["userName"] == "ops.officer")
    ops.post(f"/api/app/case-operations/{cid}/assign", {"officerUserId": me["userId"]})
    ops.post(f"/api/app/messaging/{cid}/send", {"conversationType": "CitizenOperations", "body": "Persisted message from operations", "clientMessageId": str(uuid.uuid4())})
    cit.post(f"/api/app/messaging/{cid}/send", {"conversationType": "CitizenOperations", "body": "Persisted reply from citizen", "clientMessageId": str(uuid.uuid4())})
    doc = upload_pdf(ops, cid)
    ops.post(f"/api/app/case-operations/{cid}/verify-coverage")
    ops.post(f"/api/app/case-operations/{cid}/refer-to-insurer", {})   # produces outbox work for the worker
    citizen_id = next(c for c in sim.get("/api/app/simulator/citizens") if c["userName"] == "citizen.uk")["id"]
    events = sim.post("/api/app/simulator/trigger-border-event", {"citizenId": citizen_id, "direction": "Departure", "countryCode": "GB"})
    state = {"caseId": cid, "reference": sos["referenceNumber"], "documentId": doc, "citizenBearer": cit.bearer,
             "timelineCount": len(cit.get(f"/api/app/case/{cid}/timeline")), "borderEventId": events[0]["externalEventId"], "citizenUkId": citizen_id}
    json.dump(state, open(STATE, "w"))
    print(f"PREPARED case {sos['referenceNumber']} – now restart the containers and run: python persistence_check.py verify")


def verify():
    state = json.load(open(STATE))
    cid = state["caseId"]
    # 1. Credentials issued before the restart still validate (signing keys are persisted on a volume).
    from maakom_api import _request
    detail = _request("GET", f"/api/app/case/{cid}", state["citizenBearer"])
    assert detail["referenceNumber"] == state["reference"]
    ops = Session("ops.officer")
    # 2. Case, timeline, messages and documents survived.
    timeline = ops.get(f"/api/app/case/{cid}/timeline")
    assert len(timeline) >= state["timelineCount"], (len(timeline), state["timelineCount"])
    bodies = [m["body"] for m in ops.get(f"/api/app/messaging/{cid}/messages", conversationType="CitizenOperations")]
    assert "Persisted message from operations" in bodies and "Persisted reply from citizen" in bodies, bodies
    raw = Session("citizen.france").raw(f"/api/app/document/{state['documentId']}/download")
    assert raw.startswith(b"%PDF-"), "document content lost"
    # 3. Pending background work (outbox → insurer system) completed after the restart.
    sim = Session("sysadmin")
    wait_until(lambda: not [m for m in sim.get("/api/app/simulator/outbox") if m["caseId"] == cid and not m["deadLettered"]],
               timeout=60, what="outbox drained for the case")
    detail = ops.get(f"/api/app/case/{cid}")
    assert detail["referralStatus"] == "Referred" and detail["externalInsurerReference"], detail.get("externalInsurerReference")
    # 4. A re-delivered integration event after the restart does not create a duplicate record.
    events = sim.post("/api/app/simulator/trigger-border-event", {"citizenId": state["citizenUkId"], "direction": "Departure", "countryCode": "GB",
                                                                   "reuseEventId": state["borderEventId"], "deliveryCount": 2})
    assert sum(1 for e in events if e["externalEventId"] == state["borderEventId"]) == 1
    print(f"PASS  S10 persistence & recovery: case {state['reference']}, {len(timeline)} timeline entries, messages, document, "
          f"outbox drained after restart, duplicate event ignored")


if __name__ == "__main__":
    {"prepare": prepare, "verify": verify}[sys.argv[1] if len(sys.argv) > 1 else "prepare"]()
