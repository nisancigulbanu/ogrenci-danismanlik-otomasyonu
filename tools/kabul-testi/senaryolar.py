"""Kabul testi: rapor Bölüm 7, Senaryo 1–7, çalışan API'ye karşı gerçek rol hesaplarıyla.

Yetki sınırları da aynı akış içinde denenir (ör. başka danışmanın öğrencisi 403).
UYARI: Veriyi değiştirir (not, randevu, belge, uyarı eşiği). Yalnızca YENİ KURULMUŞ demo
veritabanında çalıştırın (bkz. tools/kabul-testi/README.md). Yalnızca Python standart kütüphanesini kullanır.

Kullanım:  python tools/kabul-testi/senaryolar.py [--api http://localhost:5249]
Çıkış kodu: tüm kontroller başarılıysa 0, değilse 1.
"""
import argparse
import os
import sys
import time
from datetime import date, timedelta

# Windows konsolunda Türkçe karakterler bozulmasın
sys.stdout.reconfigure(encoding="utf-8")
sys.stderr.reconfigure(encoding="utf-8")

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from api import RESULTS, Client, check  # noqa: E402

parser = argparse.ArgumentParser(description="Senaryo 1–7 kabul testi")
parser.add_argument("--api", default="http://localhost:5249", help="API adresi")
parser.add_argument("--head", default="furkan.sari2@selcuk.edu.tr",
                    help="Bölüm başkanının e-postası (yedek profilinin verisinde P1002; veri üreticisi sabit tohumlu)")
args = parser.parse_args()
Client.base = args.api.rstrip("/")
HEAD_EMAIL = args.head

# Test belgeleri bellekte üretilir (repoya dosya konmaz). Sunucu PDF'i dosya imzasından tanır.
SMALL_PDF = b"%PDF-1.4\n% kabul testi\n1 0 obj << /Type /Catalog >> endobj\ntrailer << /Root 1 0 R >>\n%%EOF\n"
BIG_PDF = b"%PDF-1.4\n" + b"0" * (11 * 1024 * 1024)


def items(resp):
    status, body = resp
    assert status == 200, (status, body)
    return body["items"]


def wait_idle(client, seconds=180):
    end = time.time() + seconds
    while time.time() < end:
        if not client.get("/api/admin/sync")[1]["isRunning"]:
            return True
        time.sleep(1)
    return False


advisor = Client("ayse.kaya")
# Bölüm başkanı OBİS'ten gelen bir danışmandır (sahte veride P1002); bölüm başkanı görünümüne geçer
admin = Client(HEAD_EMAIL, role="DepartmentAdmin")
student = Client("220201034")
student_id = student.me["studentId"]

dept_students = items(admin.get("/api/advisor-assignments/students?pageSize=100"))
advisors = items(admin.get("/api/advisors?pageSize=100"))
ayse = next(a for a in advisors if a["email"].startswith("ayse.kaya@"))
other_adv = next(a for a in advisors if a["id"] != ayse["id"] and a["isActive"] and a["activeStudentCount"] > 0)
other_adv_client = Client(other_adv["email"].split("@")[0])

print("\n== Senaryo 1: danışman girişi, panel, arama/filtre")
check("danışman rolüyle giriş", advisor.me["roles"] == ["Advisor"])
s, dash = advisor.get("/api/advisor/dashboard")
check("panel açılır", s == 200)
own = items(advisor.get("/api/students?pageSize=100"))
check("panel öğrenci sayısı = liste", dash["studentCount"] == len(own), f"{dash['studentCount']} != {len(own)}")
check("panelde dikkat gerektirenler, bekleyen talepler, yaklaşan randevular",
      dash["attentionCount"] > 0 and dash["pendingRequestCount"] > 0 and dash["upcomingCount"] > 0)
check("arama (soyad) öğrenciyi bulur", any(f["id"] == student_id for f in items(advisor.get("/api/students?Search=Yılmaz"))))
attention = items(advisor.get("/api/students?Status=attention&pageSize=100"))
check("durum filtresi: yalnızca dikkat gerektirenler", attention and all(a["requiresAttention"] for a in attention))
others_student = next(st for st in dept_students if (st.get("assignment") or {}).get("advisorId") == other_adv["id"])
check("başka danışmanın öğrencisinin detayı 403", advisor.get(f"/api/students/{others_student['id']}")[0] == 403)

print("\n== Senaryo 2: görüşme notu")
s, detail = advisor.get(f"/api/students/{student_id}")
check("öğrenci detayı ve OBİS bilgileri", s == 200 and detail.get("gpa") is not None)
# 5.9: ders listesi, ders notları ve müfredat kapsam dışı; OBİS yalnızca toplamları verir
check("ders/not uçları yok, detayda yalnızca toplamlar",
      advisor.get(f"/api/students/{student_id}/transcript")[0] == 404
      and advisor.get(f"/api/students/{student_id}/curriculum-progress")[0] == 404
      and "currentCourses" not in detail and isinstance(detail.get("currentTermEcts"), int))
check("geçmiş görüşmeler listelenir", len(items(advisor.get(f"/api/students/{student_id}/meeting-notes"))) > 0)
alerts = advisor.get(f"/api/students/{student_id}/alerts")[1]["items"]
open_alerts = [a["id"] for a in alerts if a["discussedAt"] is None]
today = dash["today"]
note = {"meetingDate": today, "meetingType": "InPerson", "topic": "AcademicStatus",
        "summary": "Kabul testi: dönem planı konuşuldu.", "decision": "Haftalık çalışma planı", "nextStep": None,
        "isSharedWithStudent": True, "requiresFollowUp": True, "followUpReason": "Kabul testi: GANO düşüşü izlenecek",
        "nextMeetingDate": (date.fromisoformat(today) + timedelta(days=14)).isoformat(), "discussedAlertIds": open_alerts[:1]}
s, shared = advisor.post(f"/api/students/{student_id}/meeting-notes", note)
check("paylaşılan, takipli not kaydedilir", s in (200, 201), s)
private = {**note, "summary": "Kabul testi GİZLİ: yalnızca danışman", "isSharedWithStudent": False,
           "requiresFollowUp": False, "followUpReason": None, "nextMeetingDate": None, "discussedAlertIds": []}
check("paylaşılmayan not kaydedilir", advisor.post(f"/api/students/{student_id}/meeting-notes", private)[0] in (200, 201))
if open_alerts:
    alert = next(x for x in advisor.get(f"/api/students/{student_id}/alerts")[1]["items"] if x["id"] == open_alerts[0])
    check("seçilen uyarı 'görüşüldü' oldu", alert["discussedAt"] is not None)
summaries = [n.get("summary") or "" for n in items(student.get("/api/student/meeting-notes"))]
check("öğrenci paylaşılan notu görür", "Kabul testi: dönem planı konuşuldu." in summaries)
check("öğrenci paylaşılmayan notu görmez", not any("GİZLİ" in t for t in summaries))
check("öğrenci danışmanın not listesine erişemez (403)", student.get(f"/api/students/{student_id}/meeting-notes")[0] == 403)
check("başka danışman notu düzenleyemez (403)", other_adv_client.put(f"/api/meeting-notes/{shared['id']}", note)[0] == 403)

print("\n== Senaryo 3: öğrenci randevu alır, danışman başka saat önerir, öğrenci kabul eder")
s, slots = student.get("/api/appointment-slots")
check("öğrenci danışmanını ve müsait saatleri görür", s == 200 and slots["advisor"] is not None and slots["canRequest"])
free = [x for x in slots["slots"] if x["state"] == "Available"]
if len(free) < 2:
    slots = student.get(f"/api/appointment-slots?weekStart={slots['lastWeekStart']}")[1]
    free = [x for x in slots["slots"] if x["state"] == "Available"]
request = {"date": free[0]["date"], "startTime": free[0]["startTime"], "meetingType": "Online", "topic": "Career",
           "description": "Kabul testi: staj yeri seçimi"}
s, created = student.post("/api/appointments", request)
check("talep gönderilir (201)", s == 201, s)
third = {**request, "date": free[1]["date"], "startTime": free[1]["startTime"]}
check("en fazla 2 açık talep (400)", student.post("/api/appointments", third)[0] == 400)
classmate = next(iter(items(advisor.get("/api/students?Search=Ceren"))))
check("başka öğrenci aynı saati alamaz (409)", Client(classmate["studentNumber"]).post("/api/appointments", request)[0] == 409)
check("danışman talebi bekleyenlerde görür",
      any(i["id"] == created["id"] for i in items(advisor.get("/api/appointments?view=Pending"))))
advisor_slots = advisor.get(f"/api/appointment-slots?weekStart={slots['weekStart']}")[1]
alt = next(x for x in advisor_slots["slots"]
           if x["state"] == "Available" and (x["date"], x["startTime"]) != (request["date"], request["startTime"]))
s, proposed = advisor.post(f"/api/appointments/{created['id']}/propose",
                           {"date": alt["date"], "startTime": alt["startTime"], "note": "Kabul testi önerisi"})
check("danışman başka saat önerir", s == 200 and proposed["status"] == "Proposed", s)
latest = items(student.get("/api/notifications?pageSize=5"))
check("öğrenci öneriyi bildirimde görür (açıklama bildirime girmez)",
      latest and latest[0]["type"] == "AppointmentProposed" and "Kabul testi" not in latest[0]["body"])
s, accepted = student.post(f"/api/appointments/{created['id']}/accept")
check("öğrenci kabul eder → onaylandı", s == 200 and accepted["status"] == "Approved", s)
check("danışmana kabul bildirimi", items(advisor.get("/api/notifications?pageSize=5"))[0]["type"] == "AppointmentProposalAccepted")

print("\n== Senaryo 4: belge iletimi, düzeltme isteği, düzeltilmiş sürüm")
check("yanlış dosya türü reddedilir", student.upload("/api/documents", "notlar.txt", b"duz metin", "text/plain",
                                                     {"Type": "Other", "Description": "Kabul testi"})[0] in (400, 415))
check("10 MB üstü reddedilir", student.upload("/api/documents", "buyuk.pdf", BIG_PDF, "application/pdf",
                                              {"Type": "Other", "Description": "Kabul testi"})[0] in (400, 413))
s, doc = student.upload("/api/documents", "staj-sozlesmesi.pdf", SMALL_PDF, "application/pdf",
                        {"Type": "Other", "Description": "Kabul testi staj sözleşmesi"})
check("PDF yüklenir (201)", s == 201, s)
latest = items(advisor.get("/api/notifications?pageSize=5"))[0]
check("danışmana belge bildirimi", latest["type"] == "DocumentUploaded")
check("başka danışman belgeyi açamaz (403)", other_adv_client.get(f"/api/documents/{doc['id']}/file")[0] == 403)
s, reviewed = advisor.post(f"/api/documents/{doc['id']}/review", {"status": "CorrectionRequested", "note": "İmza eksik."})
check("danışman açıklamalı düzeltme ister", s == 200 and reviewed["status"] == "CorrectionRequested", s)
mine = next(x for x in items(student.get("/api/documents")) if x["id"] == doc["id"])
check("öğrenci durumu ve notu görür", mine["effectiveStatus"] == "CorrectionRequested" and mine["reviewNote"] == "İmza eksik.")
s, fixed = student.upload("/api/documents", "staj-sozlesmesi-imzali.pdf", SMALL_PDF, "application/pdf",
                          {"Type": "Other", "Description": "Kabul testi", "ReplacesDocumentId": str(doc["id"])})
check("düzeltilmiş sürüm bağlı gönderilir", s == 201 and fixed["replacesDocumentId"] == doc["id"], s)
s, done = advisor.post(f"/api/documents/{fixed['id']}/review", {"status": "Reviewed", "note": None})
check("danışman 'incelendi' der", s == 200 and done["status"] == "Reviewed", s)
check("öğrenciye 'incelendi' bildirimi", items(student.get("/api/notifications?pageSize=5"))[0]["type"] == "DocumentReviewed")

print("\n== Senaryo 5: danışman atamaları OBİS'ten gelir; bölüm başkanı yalnızca görür (6.2)")
listing = admin.get("/api/advisor-assignments/students?pageSize=50")
check("bölüm başkanı öğrencilerin danışmanlarını görür", listing[0] == 200 and listing[1]["summary"]["totalStudents"] > 0, listing[0])
advisors_before = {a["id"]: a["activeStudentCount"] for a in items(admin.get("/api/advisors?pageSize=100"))}
check("danışmanların öğrenci sayıları görünür", advisors_before.get(ayse["id"], 0) > 0)
assigned = next(st for st in listing[1]["items"] if st.get("assignment"))
check("atama geçmişi görünür", admin.get(f"/api/students/{assigned['id']}/advisor-assignments")[0] == 200)
attempt = {"studentIds": [assigned["id"]], "advisorId": other_adv["id"], "note": None}
check("bölüm başkanı atama yapamaz (uç yok)", admin.post("/api/advisor-assignments", attempt)[0] == 404)
check("danışman da atama yapamaz", advisor.post("/api/advisor-assignments", attempt)[0] == 404)
advisors_after = {a["id"]: a["activeStudentCount"] for a in items(admin.get("/api/advisors?pageSize=100"))}
check("hiçbir atama değişmedi", advisors_after == advisors_before)
check("'OBİS'ten farklı' filtresi yok (400)", admin.get("/api/advisor-assignments/students?state=ObisMismatch")[0] == 400)

print("\n== Senaryo 6: riskli öğrencilerin otomatik tespiti")
settings = admin.get("/api/settings/department")[1]
base = {k: settings[k] for k in ("gpaThreshold", "graduationEcts")}
before = advisor.get("/api/advisor/dashboard")[1]["attentionCount"]
s, _ = admin.put("/api/settings/department", {**base, "gpaThreshold": 3.0})
raised = advisor.get("/api/advisor/dashboard")[1]
check("eşik yükselince uyarılar yeniden değerlendirilir", s == 200 and raised["attentionCount"] > before)
target = next(st for st in raised["attentionStudents"] if "LowGpa" in str(st["alerts"]))
low = next(a for a in advisor.get(f"/api/students/{target['id']}/alerts")[1]["items"] if a["type"] == "LowGpa")
check("kurala takılan öğrencide açık uyarı", low["discussedAt"] is None)
s, _ = advisor.post(f"/api/students/{target['id']}/meeting-notes", {**private, "summary": "Kabul testi: GANO", "discussedAlertIds": [low["id"]]})
low = next(a for a in advisor.get(f"/api/students/{target['id']}/alerts")[1]["items"] if a["id"] == low["id"])
check("görüşme notuyla uyarı 'görüşüldü'", s in (200, 201) and low["discussedAt"] is not None)
check("danışman eşiği değiştiremez (403)", advisor.put("/api/settings/department", base)[0] == 403)
check("eşik eski değerine döndü", admin.put("/api/settings/department", base)[0] == 200)

print("\n== Senaryo 7: verilerin OBİS'ten güncellenmesi (bölüm başkanı, 10.1)")
check("diğer roller senkronizasyon ekranına erişemez (403)",
      all(c.get("/api/admin/sync")[0] == 403 for c in (advisor, other_adv_client, student)))
s, _ = admin.post("/api/admin/sync/run")
check("'Şimdi çalıştır' arka planda başlar (202)", s == 202, s)
check("çalışma biter", wait_idle(admin))
last_run = admin.get("/api/admin/sync/runs?pageSize=1")[1]["items"][0]
check("çalışma başarılı ve 'elle' olarak kaydedildi", last_run["succeeded"] and last_run["trigger"] == "Manual", last_run)
check("bölüm başkanı OBİS bağlantı ayarını görür", admin.get("/api/settings/obis-connection")[0] == 200)
check("danışman OBİS bağlantı ayarını göremez (403)", advisor.get("/api/settings/obis-connection")[0] == 403)

failed = [name for name, ok in RESULTS if not ok]
print(f"\nToplam {len(RESULTS)} kontrol, {len(RESULTS) - len(failed)} başarılı, {len(failed)} hatalı")
sys.exit(1 if failed else 0)
