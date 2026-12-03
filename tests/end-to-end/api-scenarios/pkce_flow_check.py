"""Verifies the interactive OpenID Connect flow (authorization code + PKCE) through the MA'AKOM login page, as a browser would.

  python pkce_flow_check.py ops.officer              portal client (redirect <public>/portal/)
  python pkce_flow_check.py citizen.france           citizen web client (redirect <public>/citizen/auth.html)
  python pkce_flow_check.py citizen.france --mobile  citizen mobile app (redirect sa.maakom.demo://callback), e.g. with
                                                     MAAKOM_BASE_URL=http://<LAN-IP>:8080 to check what a phone will do
Finally calls /api/app/me with the issued access token.
"""
import base64, hashlib, http.cookiejar, os, re, secrets, sys, urllib.parse, urllib.request

BASE = os.environ.get("MAAKOM_BASE_URL", "http://localhost:8080").rstrip("/")
PUBLIC = os.environ.get("MAAKOM_PUBLIC_URL", "http://localhost:8080").rstrip("/")
USER = sys.argv[1] if len(sys.argv) > 1 else "ops.officer"
MOBILE = "--mobile" in sys.argv[2:]
if MOBILE:
    CLIENT, REDIRECT = "Maakom_Citizen", "sa.maakom.demo://callback"
else:
    CLIENT, REDIRECT = ("Maakom_Citizen", f"{PUBLIC}/citizen/auth.html") if USER.startswith("citizen") else ("Maakom_Portal", f"{PUBLIC}/portal/")

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k): return None

jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(jar), NoRedirect)

def go(url, data=None):
    try:
        r = opener.open(urllib.request.Request(url, data=data))
        return r.status, r.headers, r.read().decode()
    except urllib.error.HTTPError as e:
        return e.code, e.headers, e.read().decode(errors="replace")

verifier = secrets.token_urlsafe(48)
challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).rstrip(b"=").decode()
q = urllib.parse.urlencode({"client_id": CLIENT, "redirect_uri": REDIRECT, "response_type": "code", "scope": "openid profile roles Maakom",
                            "code_challenge": challenge, "code_challenge_method": "S256", "state": "xyz"})
status, headers, _ = go(f"{BASE}/connect/authorize?{q}")
assert status == 302 and "/Account/Login" in headers["Location"], (status, headers.get("Location"))
login_url = headers["Location"] if headers["Location"].startswith("http") else BASE + headers["Location"]
status, headers, html = go(login_url)
assert status == 200
token = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', html).group(1)
return_url = urllib.parse.parse_qs(urllib.parse.urlparse(login_url).query)["ReturnUrl"][0]
form = urllib.parse.urlencode({"UserName": USER, "Password": os.environ["MAAKOM_DEMO_PASSWORD"], "ReturnUrl": return_url,
                               "Lang": "en", "__RequestVerificationToken": token}).encode()
status, headers, body = go(f"{BASE}/Account/Login?handler=Password", form)
assert status == 302, (status, body[:300])
cookie = [c for c in jar if c.name == "maakom.auth"]
assert cookie and cookie[0].path == "/connect", [(c.name, c.path) for c in jar]
status, headers, _ = go(BASE + headers["Location"] if headers["Location"].startswith("/") else headers["Location"])
assert status == 302 and headers["Location"].startswith(REDIRECT), (status, headers.get("Location"))
code = urllib.parse.parse_qs(urllib.parse.urlparse(headers["Location"]).query)["code"][0]
form = urllib.parse.urlencode({"grant_type": "authorization_code", "client_id": CLIENT, "redirect_uri": REDIRECT, "code": code, "code_verifier": verifier}).encode()
status, headers, body = go(f"{BASE}/connect/token", form)
assert status == 200 and '"access_token"' in body, (status, body[:300])
access = re.search(r'"access_token"\s*:\s*"([^"]+)"', body).group(1)
me = urllib.request.Request(f"{BASE}/api/app/me", headers={"Authorization": f"Bearer {access}", "Accept": "application/json"})
with urllib.request.urlopen(me) as r:
    assert r.status == 200 and USER in r.read().decode(), r.status
mode = " [mobile redirect]" if MOBILE else ""
print(f"PASS  OIDC authorization code + PKCE via login page for {USER} ({CLIENT}){mode} at {BASE}; auth cookie path=/connect; token accepted by /api/app/me")
