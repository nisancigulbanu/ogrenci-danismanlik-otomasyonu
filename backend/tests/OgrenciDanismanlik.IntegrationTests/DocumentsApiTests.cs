using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.AdvisorAssignments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Auditing;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Belge yükleme API'si, dosya denetimi ve yetki kuralları (rapor F10, Senaryo 4).</summary>
[Collection(DatabaseCollection.Name)]
public class DocumentsApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";
    private const string SecretName = "SAKLI7731-DOSYA.pdf";

    private static readonly byte[] PdfBytes = "%PDF-1.4\n% örnek, gerçek veri değildir\n%%EOF"u8.ToArray();
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Yükleme ve dosya denetimi ---

    [Fact]
    public async Task Student_uploads_pdf_and_file_is_stored_under_generated_name()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var response = await UploadAsync(client, @"C:\fakepath\staj_kabul.pdf", PdfBytes, DocumentType.Other, "  Yaz stajı  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        Assert.Equal("staj_kabul.pdf", item.FileName);
        Assert.Equal("Yaz stajı", item.Description);
        Assert.Equal("application/pdf", item.ContentType);
        Assert.Equal(PdfBytes.Length, item.SizeBytes);
        Assert.Equal(EffectiveDocumentStatus.Pending, item.EffectiveStatus);
        Assert.True(item.CanDelete);
        Assert.False(item.CanReview);

        await using var db = fixture.CreateContext();
        var stored = (await db.Documents.SingleAsync()).StoredFileName;
        Assert.Matches("^[0-9a-f]{32}$", stored);
        var path = Path.Combine(fixture.Factory.DocumentStoragePath, stored);
        Assert.Equal(PdfBytes, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task Fake_or_unsupported_files_are_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        // PNG içeriğinin adı .pdf yapılmış; imzası olmayan ".pdf"; desteklenmeyen uzantı; boş dosya
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.pdf", PngBytes)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.pdf", "MZ-program"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.docx", PdfBytes)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.pdf", [])).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(client, "tarama.PNG", PngBytes)).StatusCode);

        await using var db = fixture.CreateContext();
        Assert.Equal(1, await db.Documents.CountAsync());
        Assert.Single(Directory.GetFiles(fixture.Factory.DocumentStoragePath));   // reddedilenler diske yazılmadı
    }

    [Fact]
    public async Task File_larger_than_ten_megabytes_is_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var big = new byte[DocumentRules.MaxFileBytes + 1];
        PdfBytes.CopyTo(big, 0);

        var response = await UploadAsync(client, "buyuk.pdf", big);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Other_type_requires_description()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.pdf", PdfBytes, DocumentType.Other, description: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(client, "a.pdf", PdfBytes, DocumentType.Other, "Burs formu")).StatusCode);
    }

    [Fact]
    public async Task Legacy_types_are_no_longer_accepted_for_new_uploads()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        // 8.6: Staj / Dilekçe / Ders muafiyeti yerine danışman kategori açar; kategorisiz yalnızca "Diğer"
        foreach (var type in new[] { DocumentType.Internship, DocumentType.Petition, DocumentType.CourseExemption, DocumentType.Category })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "a.pdf", PdfBytes, type)).StatusCode);
        }
        await using var db = fixture.CreateContext();
        Assert.Equal(0, await db.Documents.CountAsync());
    }

    [Fact]
    public async Task Pending_limit_is_enforced()
    {
        for (var i = 0; i < DocumentRules.MaxPendingPerStudent; i++)
        {
            await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        }
        await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed);   // incelenmiş belge sayılmaz
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var list = await GetListAsync(client, "/api/documents");
        var response = await UploadAsync(client, "a.pdf", PdfBytes);

        Assert.False(list.CanUpload);
        Assert.Equal(DocumentRules.MaxPendingPerStudent, list.PendingCount);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_is_audited_with_masked_name_and_description()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        await UploadAsync(client, SecretName, PdfBytes, DocumentType.Other, "SAKLI7731-ACIKLAMA");

        await using var db = fixture.CreateContext();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityType == nameof(Document) && l.Action == AuditActions.Created);
        Assert.Contains($"\"OriginalFileName\":\"{AuditSaveChangesInterceptor.MaskedValue}\"", log.Details);
        Assert.DoesNotContain("RowVersion", log.Details);
        var leaked = await db.AuditLogs.Where(l => l.Details!.Contains("SAKLI7731")).Select(l => l.Action + " " + l.Details).ToListAsync();
        Assert.True(leaked.Count == 0, string.Join(" | ", leaked));
    }

    // --- Görme ve indirme ---

    [Fact]
    public async Task Student_sees_and_downloads_only_own_documents()
    {
        var own = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var other = await AddAsync(_seed.Elif, DocumentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        Assert.Equal([own], (await GetListAsync(client, "/api/documents")).Items.Select(d => d.Id));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/documents/{own}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/documents/{other}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/documents/{other}")).StatusCode);
    }

    [Fact]
    public async Task Download_returns_file_with_safe_headers_and_is_audited()
    {
        var id = await AddAsync(_seed.Mehmet, DocumentStatus.Pending, fileName: "dilekçe şubat.pdf");
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        var response = await advisor.GetAsync($"/api/documents/{id}/file");
        var inline = await advisor.GetAsync($"/api/documents/{id}/file?inline=true");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PdfBytes, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("dilekçe şubat.pdf", response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("inline", inline.Content.Headers.ContentDisposition!.DispositionType);

        await using var db = fixture.CreateContext();
        Assert.Equal(2, await db.AuditLogs.CountAsync(l => l.Action == AuditActions.DocumentDownloaded && l.EntityId == id.ToString()));
    }

    [Fact]
    public async Task Advisor_sees_only_active_students_documents()
    {
        var mehmet = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var zeynep = await AddAsync(_seed.Zeynep, DocumentStatus.Pending);
        var a1 = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);

        Assert.Equal([mehmet], (await GetListAsync(a1, "/api/documents?view=Pending")).Items.Select(d => d.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync($"/api/documents/{zeynep}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewAsync(a1, zeynep, DocumentStatus.Reviewed)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a1.GetAsync($"/api/documents?studentId={_seed.Zeynep.Id}")).StatusCode);
    }

    [Fact]
    public async Task Access_moves_to_new_advisor_with_full_history()
    {
        var reviewed = await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed);
        var pending = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        await TestObis.ReassignAsync(fixture.Factory, [_seed.Mehmet.Id], _seed.A2.Id);   // OBİS'te danışman değişti
        var oldAdvisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var newAdvisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA2);

        Assert.Empty((await GetListAsync(oldAdvisor, "/api/documents")).Items);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewAsync(oldAdvisor, pending, DocumentStatus.Reviewed)).StatusCode);
        Assert.Equal([pending, reviewed], (await GetListAsync(newAdvisor, "/api/documents")).Items.Select(d => d.Id));
        Assert.Equal(HttpStatusCode.OK, (await ReviewAsync(newAdvisor, pending, DocumentStatus.Reviewed)).StatusCode);
    }

    [Fact]
    public async Task System_admin_has_no_access()
    {
        var id = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "sistem.admin");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/documents")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/documents/{id}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(client, "a.pdf", PdfBytes)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewAsync(client, id, DocumentStatus.Reviewed)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/documents/{id}")).StatusCode);
    }

    [Fact]
    public async Task Department_admin_views_documents_of_a_department_student_read_only()
    {
        var id = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        await AddAsync(_seed.Zeynep, DocumentStatus.Pending);
        var client = await TestUsers.ClientForAsync(fixture.Factory, "bolum.admin");

        // Yalnızca öğrenci detayından (studentId ile); bölüm genelinde belge kuyruğu yok
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/documents")).StatusCode);
        var list = await GetListAsync(client, $"/api/documents?studentId={_seed.Mehmet.Id}");
        var item = Assert.Single(list.Items);
        Assert.Equal((false, false, false), (item.CanReview, item.CanDelete, item.CanReplace));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/documents/{id}/file")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(client, "a.pdf", PdfBytes)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewAsync(client, id, DocumentStatus.Reviewed)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/documents/{id}")).StatusCode);
    }

    // --- İnceleme ---

    [Fact]
    public async Task Advisor_reviews_and_correction_requires_note()
    {
        var first = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var second = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        Assert.Equal(HttpStatusCode.Forbidden, (await ReviewAsync(student, first, DocumentStatus.Reviewed)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ReviewAsync(advisor, first, DocumentStatus.CorrectionRequested)).StatusCode);

        var reviewed = await ReviewAsync(advisor, first, DocumentStatus.Reviewed);
        var item = (await reviewed.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        Assert.Equal(DocumentStatus.Reviewed, item.Status);
        Assert.Equal("Dr. Öğr. Üyesi Test A1", item.ReviewedByName);
        Assert.NotNull(item.ReviewedAt);
        Assert.False(item.CanReview);
        Assert.Equal(HttpStatusCode.Conflict, (await ReviewAsync(advisor, first, DocumentStatus.CorrectionRequested, "x")).StatusCode);

        var correction = await ReviewAsync(advisor, second, DocumentStatus.CorrectionRequested, "İmza eksik.");
        Assert.Equal("İmza eksik.", (await correction.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!.ReviewNote);
    }

    // --- Silme ---

    [Fact]
    public async Task Student_deletes_only_pending_document_and_file_is_removed()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);
        var uploaded = (await (await UploadAsync(client, "a.pdf", PdfBytes)).Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        var reviewed = await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed);
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, AdvisorA1);
        string storedPath;
        await using (var before = fixture.CreateContext())
        {
            storedPath = Path.Combine(fixture.Factory.DocumentStoragePath,
                (await before.Documents.SingleAsync(d => d.Id == uploaded.Id)).StoredFileName);
        }
        Assert.True(File.Exists(storedPath));

        Assert.Equal(HttpStatusCode.Forbidden, (await advisor.DeleteAsync($"/api/documents/{uploaded.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/documents/{reviewed}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/documents/{uploaded.Id}")).StatusCode);

        Assert.False(File.Exists(storedPath));
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.EntityType == nameof(Document) && l.Action == AuditActions.Deleted
            && l.EntityId == uploaded.Id.ToString()));
    }

    // --- Düzeltilmiş sürüm ---

    [Fact]
    public async Task Corrected_version_replaces_document_requested_for_correction()
    {
        var original = await AddAsync(_seed.Mehmet, DocumentStatus.CorrectionRequested, type: DocumentType.CourseExemption);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        var before = (await GetListAsync(student, "/api/documents")).Items.Single();
        Assert.True(before.CanReplace);

        // Tür formda farklı gönderilse de önceki belgeden alınır
        var response = await UploadAsync(student, "duzeltilmis.png", PngBytes, DocumentType.Petition, replaces: original);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var replacement = (await response.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        Assert.Equal(original, replacement.ReplacesDocumentId);
        Assert.Equal(DocumentType.CourseExemption, replacement.Type);
        Assert.Equal("belge.pdf", replacement.ReplacesFileName);

        var old = (await GetListAsync(student, "/api/documents")).Items.Single(d => d.Id == original);
        Assert.Equal(EffectiveDocumentStatus.Replaced, old.EffectiveStatus);
        Assert.Equal(replacement.Id, old.ReplacedByDocumentId);
        Assert.False(old.CanReplace);

        // İkinci düzeltme reddedilir; düzeltilmiş sürüm geri çekilince yeniden gönderilebilir
        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync(student, "b.pdf", PdfBytes, replaces: original)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await student.DeleteAsync($"/api/documents/{replacement.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(student, "c.pdf", PdfBytes, replaces: original)).StatusCode);
    }

    [Fact]
    public async Task Only_own_correction_requested_documents_can_be_replaced()
    {
        var pending = await AddAsync(_seed.Mehmet, DocumentStatus.Pending);
        var reviewed = await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed);
        var others = await AddAsync(_seed.Elif, DocumentStatus.CorrectionRequested);
        var student = await TestUsers.ClientForAsync(fixture.Factory, StudentMehmet);

        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync(student, "a.pdf", PdfBytes, replaces: pending)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await UploadAsync(student, "a.pdf", PdfBytes, replaces: reviewed)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(student, "a.pdf", PdfBytes, replaces: others)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(student, "a.pdf", PdfBytes, replaces: 999999)).StatusCode);
    }

    // --- Yardımcılar ---

    private static Task<HttpResponseMessage> UploadAsync(
        HttpClient client, string fileName, byte[] content, DocumentType type = DocumentType.Other,
        string? description = "Burs formu", int? replaces = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        form.Add(new StringContent(type.ToString()), "type");
        if (description is not null)
        {
            form.Add(new StringContent(description), "description");
        }
        if (replaces is not null)
        {
            form.Add(new StringContent(replaces.Value.ToString()), "replacesDocumentId");
        }
        return client.PostAsync("/api/documents", form);
    }

    private static Task<HttpResponseMessage> ReviewAsync(HttpClient client, int id, DocumentStatus status, string? note = null) =>
        client.PostAsJsonAsync($"/api/documents/{id}/review", new ReviewDocumentRequest(status, note), TestUsers.Json);

    private static async Task<DocumentList> GetListAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentList>(TestUsers.Json))!;
    }

    /// <summary>Belgeyi doğrudan ekler: dosyayı test klasörüne yazar, kaydı veritabanına ekler.</summary>
    private async Task<int> AddAsync(Student student, DocumentStatus status, DocumentType type = DocumentType.Petition,
        string fileName = "belge.pdf")
    {
        var stored = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(fixture.Factory.DocumentStoragePath);
        await File.WriteAllBytesAsync(Path.Combine(fixture.Factory.DocumentStoragePath, stored), PdfBytes);

        await using var db = fixture.CreateContext();
        var document = new Document
        {
            StudentId = student.Id,
            Type = type,
            OriginalFileName = fileName,
            StoredFileName = stored,
            ContentType = "application/pdf",
            SizeBytes = PdfBytes.Length,
            Status = status,
            ReviewedAt = status == DocumentStatus.Pending ? null : DateTime.UtcNow,
            ReviewNote = status == DocumentStatus.CorrectionRequested ? "Düzeltin." : null,
            UploadedAt = DateTime.UtcNow
        };
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        // Sıralama testleri için yükleme zamanları farklı olsun
        await Task.Delay(5);
        return document.Id;
    }

    private sealed record Seed(Student Mehmet, Student Elif, Student Zeynep, Advisor A1, Advisor A2);

    private async Task<Seed> SeedAsync()
    {
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student(StudentMehmet, bm);
        var elif = TestData.Student(StudentElif, bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(a1, a2, mehmet, elif, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(elif, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();

        await TestUsers.CreateAsync(fixture.Factory, AdvisorA1, Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, AdvisorA2, Roles.Advisor, advisorId: a2.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentMehmet, Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, StudentElif, Roles.Student, studentId: elif.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);

        // Önceki testlerden kalan dosyalar sayımları bozmasın
        if (Directory.Exists(fixture.Factory.DocumentStoragePath))
        {
            foreach (var file in Directory.GetFiles(fixture.Factory.DocumentStoragePath))
            {
                File.Delete(file);
            }
        }
        return new Seed(mehmet, elif, zeynep, a1, a2);
    }
}
