"""Kabul betiği için küçük HTTP istemcisi (yalnızca Python standart kütüphanesi). Token'lar ekrana yazdırılmaz."""
import json
import urllib.error
import urllib.parse
import urllib.request
import uuid

DEMO_PASSWORD = "Demo123!"


class Client:
    """Bir demo hesabıyla giriş yapar; yeni veritabanında istenen KVKK onayını da verir."""

    base = "http://localhost:5249"

    def __init__(self, user: str):
        self.user = user
        self.token = None
        status, body = self.call("POST", "/api/auth/login", {"userName": user, "password": DEMO_PASSWORD})
        if status != 200:
            raise SystemExit(f"'{user}' ile giriş yapılamadı (HTTP {status}). API çalışıyor mu, demo hesaplar açık mı?")
        self.token = body["accessToken"]
        self.me = body["user"]
        # KVKK onayı yeni token döndürür; eski token'la devam edilirse istekler 403 alır
        if self.me.get("kvkkConsentRequired"):
            status, body = self.call("POST", "/api/kvkk/consent", {})
            if status != 200:
                raise SystemExit(f"'{user}' için KVKK onayı verilemedi (HTTP {status}).")
            self.token = body["accessToken"]
            self.me = body["user"]

    def call(self, method, path, body=None, raw=None, content_type="application/json"):
        data = raw if raw is not None else (json.dumps(body).encode() if body is not None else None)
        req = urllib.request.Request(self.base + urllib.parse.quote(path, safe="/?&=:%"), data=data, method=method)
        if data is not None:
            req.add_header("Content-Type", content_type)
        if self.token:
            req.add_header("Authorization", "Bearer " + self.token)
        try:
            with urllib.request.urlopen(req) as r:
                text = r.read()
                return r.status, (json.loads(text) if text and r.headers.get_content_type() == "application/json" else text)
        except urllib.error.HTTPError as e:
            text = e.read()
            try:
                return e.code, json.loads(text)
            except ValueError:
                return e.code, text
        except urllib.error.URLError as e:
            raise SystemExit(f"API'ye ulaşılamadı ({self.base}): {e.reason}. API çalışıyor mu, adres doğru mu (--api)?")

    def get(self, path):
        return self.call("GET", path)

    def post(self, path, body=None):
        return self.call("POST", path, body if body is not None else {})

    def put(self, path, body):
        return self.call("PUT", path, body)

    def upload(self, path, filename, content, content_type, fields):
        boundary = uuid.uuid4().hex
        parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode() for k, v in fields.items()]
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{filename}"\r\n'
                     f"Content-Type: {content_type}\r\n\r\n".encode() + content + b"\r\n")
        parts.append(f"--{boundary}--\r\n".encode())
        return self.call("POST", path, raw=b"".join(parts), content_type=f"multipart/form-data; boundary={boundary}")


RESULTS: list[tuple[str, bool]] = []


def check(name, ok, detail=""):
    RESULTS.append((name, bool(ok)))
    print(("  OK   " if ok else "  HATA ") + name + (f"  [{detail}]" if detail and not ok else ""), flush=True)
    return ok
