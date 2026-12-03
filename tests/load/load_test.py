"""
Basic load test for the MA'AKOM evaluation deployment (standard library only).

Measures latency of the two most important operations under concurrency:
  - SOS submission (POST /api/app/case/sos)           – target: p95 < 1000 ms, 0 errors, persistence < 5 s (SLA)
  - Operations inbox read (GET /api/app/case?Scope=active) – target: p95 < 1500 ms
Usage: MAAKOM_BASE_URL=... MAAKOM_DEMO_PASSWORD=... MAAKOM_TEST_CLIENT_SECRET=... python load_test.py [users] [requests_per_user]
"""
import json
import os
import statistics
import sys
import time
import uuid
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "end-to-end", "api-scenarios"))
from maakom_api import Session, _request  # noqa: E402

USERS = int(sys.argv[1]) if len(sys.argv) > 1 else 20
PER_USER = int(sys.argv[2]) if len(sys.argv) > 2 else 10


def pct(values, p):
    values = sorted(values)
    k = max(0, min(len(values) - 1, int(round(p / 100 * (len(values) - 1)))))
    return values[k]


def run():
    citizens = ["citizen.france", "citizen.uk", "citizen.thailand", "citizen.turkiye", "citizen.demo"]
    sessions = {u: Session(u) for u in citizens}
    ops = Session("ops.officer")
    sos_lat, list_lat, errors, case_ids = [], [], [], []

    def sos_worker(i):
        s = sessions[citizens[i % len(citizens)]]
        for _ in range(PER_USER):
            t = time.perf_counter()
            try:
                r = _request("POST", "/api/app/case/sos", s.bearer, body={"clientRequestId": str(uuid.uuid4()), "category": "AcuteIllness",
                                                                           "countryCode": "FR", "description": "load test", "viaWeb": True})
                sos_lat.append((time.perf_counter() - t) * 1000)
                case_ids.append(r["caseId"])
            except Exception as e:  # noqa: BLE001
                errors.append(f"sos: {e}")

    def list_worker(_):
        for _ in range(PER_USER):
            t = time.perf_counter()
            try:
                _request("GET", "/api/app/case?Scope=active&MaxResultCount=50", ops.bearer)
                list_lat.append((time.perf_counter() - t) * 1000)
            except Exception as e:  # noqa: BLE001
                errors.append(f"list: {e}")

    started = time.perf_counter()
    with ThreadPoolExecutor(max_workers=USERS * 2) as pool:
        list(pool.map(sos_worker, range(USERS)))
        list(pool.map(list_worker, range(USERS)))
    elapsed = time.perf_counter() - started

    # Clean up the load-test cases so they do not pollute the operations inbox.
    for cid in case_ids:
        try:
            _request("POST", f"/api/app/case-operations/{cid}/cancel", ops.bearer, body={"reason": "Load test clean-up"})
        except Exception:  # noqa: BLE001
            pass

    result = {
        "users": USERS, "requestsPerUser": PER_USER, "durationSeconds": round(elapsed, 1), "errors": len(errors),
        "sos": {"count": len(sos_lat), "p50ms": round(pct(sos_lat, 50)), "p95ms": round(pct(sos_lat, 95)), "maxms": round(max(sos_lat)), "meanms": round(statistics.mean(sos_lat))},
        "inbox": {"count": len(list_lat), "p50ms": round(pct(list_lat, 50)), "p95ms": round(pct(list_lat, 95)), "maxms": round(max(list_lat)), "meanms": round(statistics.mean(list_lat))},
    }
    result["targetsMet"] = result["errors"] == 0 and result["sos"]["p95ms"] < 1000 and result["inbox"]["p95ms"] < 1500
    print(json.dumps(result, indent=2))
    if errors:
        print("\n".join(errors[:10]))
    return 0 if result["targetsMet"] else 1


if __name__ == "__main__":
    sys.exit(run())
