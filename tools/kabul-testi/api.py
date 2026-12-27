"""Kabul betiği için küçük HTTP istemcisi (yalnızca Python standart kütüphanesi). Token'lar ekrana yazdırılmaz."""
import json
import urllib.error
import urllib.parse
import urllib.request
import uuid

# API'nin "yedek" profilinde (uygulama içi sahte veri) herkes için kabul edilen şifre: launchSettings.json, Obis__Fake__Password
DEMO_PASSWORD = "Yedek2026!"


def email_for(user: str) -> str:
    """Kısa ad → kurumsal e-posta: öğrenci numarası → no@ogr.selcuk.edu.tr, personel → ad@selcuk.edu.tr."""
    if "@" in user:
        return user
    return f"{user}@ogr.selcuk.edu.tr" if user.isdigit() else f"{user}@selcuk.edu.tr"


class Client:
    """
    Kurumsal e-postayla giriş yapar; yeni hesapta istenen KVKK onayını da verir.
    role verilirse (ör. bölüm başkanı için "DepartmentAdmin") oturum o görünüme geçirilir.
    """

    base = "http://localhost:5249"

    def __init__(self, user: str, role: str | None = None):
        self.user = email_for(user)
        self.token = None
        status, body = self.call("POST", "/api/auth/login", {"email": self.user, "password": DEMO_PASSWORD})
        if status != 200:
            raise SystemExit(f"'{self.user}' ile giriş yapılamadı (HTTP {status}). API yedek profiliyle mi çalışıyor?")
        self._take(body)
        # KVKK onayı yeni token döndürür; eski token'la devam edilirse istekler 403 alır
        if self.me.get("kvkkConsentRequired"):
            # 9.3: rolün tüm maddeleri işaretlenmeli (öğrenci: açık rıza maddeleri, personel: gizlilik taahhüdü)
            _, docs = self.call("GET", "/api/kvkk/documents")
            items = docs["studentItems"] if "Student" in self.me["roles"] else docs["staffItems"]
            status, body = self.call("POST", "/api/kvkk/consent", {"acceptedItems": [i["key"] for i in items]})
            if status != 200:
                raise SystemExit(f"'{self.user}' için KVKK onayı verilemedi (HTTP {status}).")
            self._take(body)
        if role and role not in self.me["roles"]:
            status, body = self.call("POST", "/api/auth/switch-role", {"role": role, "refreshToken": self.refresh_token})
            if status != 200:
                raise SystemExit(f"'{self.user}' {role} görünümüne geçemedi (HTTP {status}). Bölüm başkanı bu kişi mi?")
            self._take(body)

    def _take(self, body):
        self.token = body["accessToken"]
        self.refresh_token = body.get("refreshToken")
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
        try:
            return self.call("POST", path, raw=b"".join(parts), content_type=f"multipart/form-data; boundary={boundary}")
        except (ConnectionAbortedError, ConnectionResetError, BrokenPipeError):
            # Sunucu boyut sınırını aşan isteği gövdeyi okumadan reddedip bağlantıyı kapatabilir; istemci gönderimi
            # bitirmeden bu olursa 413 yanıtını göremez. Bu durum "çok büyük" (413) reddi sayılır (zamanlamaya bağlıydı).
            return 413, None


RESULTS: list[tuple[str, bool]] = []


def check(name, ok, detail=""):
    RESULTS.append((name, bool(ok)))
    print(("  OK   " if ok else "  HATA ") + name + (f"  [{detail}]" if detail and not ok else ""), flush=True)
    return ok
