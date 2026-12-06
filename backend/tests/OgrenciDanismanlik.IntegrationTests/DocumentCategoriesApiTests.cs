using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Danışmanın açtığı belge kategorileri, kategoriye yükleme ve dönem sonu arşivi (8.6).</summary>
[Collection(DatabaseCollection.Name)]
public class DocumentCategoriesApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string AdvisorA1 = "ayse.kaya";
    private const string AdvisorA2 = "veli.demir";
    private const string StudentMehmet = "220201034";
    private const string StudentElif = "230201012";

    private static readonly byte[] PdfBytes = "%PDF-1.4\n% örnek, gerçek veri değildir\n%%EOF"u8.ToArray();
    private static DateOnly Today => TestClock.Today;

    private Seed _seed = null!;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        _seed = await SeedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Kategori açma ve bildirim ---

    [Fact]
    public async Task Advisor_opens_category_for_selected_students_who_are_notified()
    {
        var advisor = await Client(AdvisorA1);

        var created = await CreateAsync(advisor, "  Staj defteri  ", [_seed.Mehmet.Id], description: "İmzalı ve kaşeli");

        Assert.Equal("Staj defteri", created.Category.Name);
        Assert.Equal(DocumentCategoryState.Open, created.Category.State);
        Assert.Equal((1, 0), (created.Category.StudentCount, created.Category.SubmittedCount));
        Assert.Equal(CategorySubmissionStatus.NotSubmitted, Assert.Single(created.Students).Status);

        await using var db = fixture.CreateContext();
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal((NotificationType.DocumentRequested, _seed.Mehmet.Id), (notification.Type, notification.RecipientStudentId));
        Assert.Equal("Danışmanınız \"Staj defteri\" belgesini istiyor", notification.Title);
        Assert.Equal($"Son gün: {Today.AddDays(30).ToString("d MMM yyyy", new System.Globalization.CultureInfo("tr-TR"))}", notification.Body);

        // Seçilen öğrenci görür, seçilmeyen görmez
        var mehmet = await StudentCategoriesAsync(await Client(StudentMehmet));
        Assert.Equal(("Staj defteri", true), (Assert.Single(mehmet).Name, mehmet[0].CanUpload));
        Assert.Empty(await StudentCategoriesAsync(await Client(StudentElif)));
    }

    [Fact]
    public async Task Category_is_validated_and_only_open_to_active_advisees()
    {
        var advisor = await Client(AdvisorA1);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, new("  ", null, Today, Today.AddDays(5), [_seed.Mehmet.Id]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, new("A", null, Today, Today.AddDays(-1), [_seed.Mehmet.Id]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, new("A", null, Today.AddDays(-10), Today.AddDays(-1), [_seed.Mehmet.Id]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, new("A", null, Today, Today.AddDays(400), [_seed.Mehmet.Id]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(advisor, new("A", null, Today, Today.AddDays(5), []))).StatusCode);
        // Zeynep başka danışmanın öğrencisi
        Assert.Equal(HttpStatusCode.Forbidden,
            (await PostAsync(advisor, new("A", null, Today, Today.AddDays(5), [_seed.Mehmet.Id, _seed.Zeynep.Id]))).StatusCode);

        // Öğrenci seçeneği yalnızca aktif öğrenciler
        var options = await advisor.GetFromJsonAsync<List<CategoryStudentOption>>("/api/document-categories/student-options", TestUsers.Json);
        Assert.Equal([_seed.Mehmet.Id, _seed.Elif.Id], options!.Select(o => o.Id).Order());

        await using var db = fixture.CreateContext();
        Assert.False(await db.DocumentCategories.AnyAsync());
        Assert.False(await db.Notifications.AnyAsync());
    }

    [Fact]
    public async Task Only_advisors_manage_and_only_their_own_categories()
    {
        var category = (await CreateAsync(await Client(AdvisorA1), "Staj defteri", [_seed.Mehmet.Id])).Category.Id;
        var other = await Client(AdvisorA2);
        var request = new DocumentCategoryRequest("Başka", null, Today, Today.AddDays(5), [_seed.Zeynep.Id]);

        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/document-categories/{category}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync($"/api/document-categories/{category}", request, TestUsers.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync($"/api/document-categories/{category}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/document-categories/{category}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/document-categories/999999")).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<DocumentCategoryItem>>("/api/document-categories", TestUsers.Json))!);

        foreach (var user in new[] { StudentMehmet, "bolum.admin", "sistem.admin" })
        {
            var client = await Client(user);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/document-categories")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, request)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await (await Client(AdvisorA1)).GetAsync("/api/student/document-categories")).StatusCode);
    }

    // --- Kategoriye yükleme ---

    [Fact]
    public async Task Selected_student_uploads_to_open_category_and_advisor_tracks_who_submitted()
    {
        var advisor = await Client(AdvisorA1);
        var category = (await CreateAsync(advisor, "Staj defteri", [_seed.Mehmet.Id, _seed.Elif.Id])).Category.Id;
        var mehmet = await Client(StudentMehmet);

        var response = await UploadAsync(mehmet, category);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        Assert.Equal((DocumentType.Category, category, "Staj defteri"), (item.Type, item.DocumentCategoryId, item.CategoryName));

        // Danışmana kategori adıyla bildirim
        await using (var db = fixture.CreateContext())
        {
            var uploaded = await db.Notifications.SingleAsync(n => n.Type == NotificationType.DocumentUploaded);
            Assert.Equal($"Test {StudentMehmet} · Staj defteri", uploaded.Body);
        }

        var detail = (await advisor.GetFromJsonAsync<DocumentCategoryDetail>($"/api/document-categories/{category}", TestUsers.Json))!;
        Assert.Equal((2, 1, 1), (detail.Category.StudentCount, detail.Category.SubmittedCount, detail.Category.PendingCount));
        // Yüklemeyen önce
        Assert.Equal([(_seed.Elif.Id, CategorySubmissionStatus.NotSubmitted), (_seed.Mehmet.Id, CategorySubmissionStatus.Pending)],
            detail.Students.Select(s => (s.StudentId, s.Status)));
        Assert.False(detail.Category.CanDelete);

        // Kategori süzgeci
        Assert.Equal([item.Id], (await ListAsync(advisor, $"/api/documents?categoryId={category}")).Items.Select(d => d.Id));
        var studentView = Assert.Single(await StudentCategoriesAsync(mehmet));
        Assert.Equal(CategorySubmissionStatus.Pending, studentView.Status);
    }

    [Fact]
    public async Task Upload_is_rejected_for_unselected_upcoming_closed_or_unknown_category()
    {
        var advisor = await Client(AdvisorA1);
        var onlyElif = (await CreateAsync(advisor, "Elif'e", [_seed.Elif.Id])).Category.Id;
        var upcoming = (await CreateAsync(advisor, "Yakında", [_seed.Mehmet.Id], opensOn: Today.AddDays(3))).Category.Id;
        var closed = (await CreateAsync(advisor, "Kapanan", [_seed.Mehmet.Id])).Category.Id;
        Assert.Equal(HttpStatusCode.OK, (await advisor.PostAsync($"/api/document-categories/{closed}/close", null)).StatusCode);
        var mehmet = await Client(StudentMehmet);

        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(mehmet, onlyElif)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(mehmet, upcoming)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(mehmet, closed)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(mehmet, 999999)).StatusCode);

        // Yakında açılacak görünür ama yüklenemez; kapatılan görünmez
        var visible = Assert.Single(await StudentCategoriesAsync(mehmet));
        Assert.Equal((upcoming, DocumentCategoryState.Upcoming, false), (visible.Id, visible.State, visible.CanUpload));

        await using var db = fixture.CreateContext();
        Assert.False(await db.Documents.AnyAsync());
        // Gelecekte açılacak kategorinin bildirimi açılış tarihini de söyler
        var upcomingNotice = await db.Notifications.SingleAsync(n => n.Title.Contains("Yakında"));
        Assert.StartsWith("Yükleme ", upcomingNotice.Body);
    }

    [Fact]
    public async Task Corrected_version_can_be_sent_after_category_closes()
    {
        var advisor = await Client(AdvisorA1);
        var category = (await CreateAsync(advisor, "Staj defteri", [_seed.Mehmet.Id])).Category.Id;
        var mehmet = await Client(StudentMehmet);
        var first = (await (await UploadAsync(mehmet, category)).Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        await advisor.PostAsJsonAsync($"/api/documents/{first.Id}/review",
            new ReviewDocumentRequest(DocumentStatus.CorrectionRequested, "İmza eksik"), TestUsers.Json);
        await advisor.PostAsync($"/api/document-categories/{category}/close", null);

        var response = await UploadAsync(mehmet, categoryId: null, replaces: first.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var replacement = (await response.Content.ReadFromJsonAsync<DocumentItem>(TestUsers.Json))!;
        Assert.Equal((DocumentType.Category, category), (replacement.Type, replacement.DocumentCategoryId));
        await using var db = fixture.CreateContext();
        var correction = await db.Notifications.SingleAsync(n => n.Type == NotificationType.DocumentCorrectionRequested);
        Assert.Equal("Staj defteri", correction.Body);
    }

    [Fact]
    public async Task Student_no_longer_sees_old_advisors_categories_after_advisor_change()
    {
        var category = (await CreateAsync(await Client(AdvisorA1), "Staj defteri", [_seed.Mehmet.Id])).Category.Id;
        await TestObis.ReassignAsync(fixture.Factory, [_seed.Mehmet.Id], _seed.A2.Id);
        var mehmet = await Client(StudentMehmet);

        Assert.Empty(await StudentCategoriesAsync(mehmet));
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(mehmet, category)).StatusCode);

        // Eski danışman kategoriyi görür ama öğrenci artık onun öğrencisi değil; listede işaretlenir
        var detail = (await (await Client(AdvisorA1)).GetFromJsonAsync<DocumentCategoryDetail>(
            $"/api/document-categories/{category}", TestUsers.Json))!;
        Assert.False(Assert.Single(detail.Students).IsActiveAdvisee);
    }

    // --- Düzenleme, kapatma, silme ---

    [Fact]
    public async Task Editing_notifies_only_newly_added_students()
    {
        var advisor = await Client(AdvisorA1);
        var category = (await CreateAsync(advisor, "Staj defteri", [_seed.Mehmet.Id])).Category.Id;

        var response = await advisor.PutAsJsonAsync($"/api/document-categories/{category}",
            new DocumentCategoryRequest("Staj defteri (imzalı)", null, Today, Today.AddDays(40), [_seed.Elif.Id]), TestUsers.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<DocumentCategoryDetail>(TestUsers.Json))!;
        Assert.Equal(_seed.Elif.Id, Assert.Single(detail.Students).StudentId);
        await using var db = fixture.CreateContext();
        var notifications = await db.Notifications.OrderBy(n => n.Id).ToListAsync();
        Assert.Equal([_seed.Mehmet.Id, _seed.Elif.Id], notifications.Select(n => n.RecipientStudentId!.Value));
        Assert.Contains("Staj defteri (imzalı)", notifications[1].Title);
        Assert.Empty(await StudentCategoriesAsync(await Client(StudentMehmet)));   // çıkarılan öğrenci artık görmez
    }

    [Fact]
    public async Task Closed_category_cannot_be_edited_and_category_with_documents_cannot_be_deleted()
    {
        var advisor = await Client(AdvisorA1);
        var empty = (await CreateAsync(advisor, "Boş", [_seed.Mehmet.Id])).Category.Id;
        var used = (await CreateAsync(advisor, "Dolu", [_seed.Mehmet.Id])).Category.Id;
        await UploadAsync(await Client(StudentMehmet), used);

        Assert.Equal(HttpStatusCode.Conflict, (await advisor.DeleteAsync($"/api/document-categories/{used}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await advisor.DeleteAsync($"/api/document-categories/{empty}")).StatusCode);

        var closed = (await (await advisor.PostAsync($"/api/document-categories/{used}/close", null))
            .Content.ReadFromJsonAsync<DocumentCategoryDetail>(TestUsers.Json))!;
        Assert.Equal((DocumentCategoryState.Closed, false, false), (closed.Category.State, closed.Category.CanEdit, closed.Category.CanClose));
        Assert.Equal(HttpStatusCode.Conflict, (await advisor.PutAsJsonAsync($"/api/document-categories/{used}",
            new DocumentCategoryRequest("Yeni", null, Today, Today.AddDays(5), [_seed.Mehmet.Id]), TestUsers.Json)).StatusCode);

        var list = (await advisor.GetFromJsonAsync<List<DocumentCategoryItem>>("/api/document-categories", TestUsers.Json))!;
        Assert.Equal((used, 1, 1), (Assert.Single(list).Id, list[0].SubmittedCount, list[0].DocumentCount));
    }

    // --- Dönem sonu arşivi ---

    [Fact]
    public async Task Settled_documents_of_past_terms_move_to_archive_while_open_work_stays()
    {
        var oldDay = Today.AddYears(-1).AddDays(-30);
        var oldTerm = AvailabilityTermRules.ForDate(oldDay, []);
        var archivedReviewed = await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed, oldDay);
        var oldPending = await AddAsync(_seed.Mehmet, DocumentStatus.Pending, oldDay);
        var oldCorrection = await AddAsync(_seed.Mehmet, DocumentStatus.CorrectionRequested, oldDay);
        var currentReviewed = await AddAsync(_seed.Mehmet, DocumentStatus.Reviewed, Today);
        var advisor = await Client(AdvisorA1);

        var current = await ListAsync(advisor, "/api/documents?scope=Current");
        Assert.Equal([currentReviewed, oldCorrection, oldPending], current.Items.Select(d => d.Id));
        Assert.All(current.Items, d => Assert.False(d.IsArchived));

        var archive = await ListAsync(advisor, "/api/documents?scope=Archive");
        var item = Assert.Single(archive.Items);
        Assert.Equal(archivedReviewed, item.Id);
        Assert.True(item.IsArchived);
        Assert.Equal((false, false, false), (item.CanReview, item.CanDelete, item.CanReplace));

        // Dönem seçici ve tek dönem süzgeci
        var terms = await advisor.GetFromJsonAsync<List<DocumentArchiveTerm>>("/api/documents/archive-terms", TestUsers.Json);
        Assert.Equal(oldTerm.Label, Assert.Single(terms!).Label);
        Assert.Single((await ListAsync(advisor,
            $"/api/documents?scope=Archive&academicYear={oldTerm.AcademicYear}&season={oldTerm.Season}")).Items);
        var other = AvailabilityTermRules.Previous(oldTerm);
        Assert.Empty((await ListAsync(advisor,
            $"/api/documents?scope=Archive&academicYear={other.AcademicYear}&season={other.Season}")).Items);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await advisor.GetAsync("/api/documents?scope=Archive&academicYear=2025&season=Fall")).StatusCode);

        // Kapsam verilmezse hepsi (öğrenci detayı); öğrenci de kendi arşivini görür
        Assert.Equal(4, (await ListAsync(advisor, "/api/documents")).TotalCount);
        Assert.Single((await ListAsync(await Client(StudentMehmet), "/api/documents?scope=Archive")).Items);
    }

    [Fact]
    public async Task Department_admin_sees_category_name_read_only()
    {
        var category = (await CreateAsync(await Client(AdvisorA1), "Staj defteri", [_seed.Mehmet.Id])).Category.Id;
        await UploadAsync(await Client(StudentMehmet), category);
        var head = await Client("bolum.admin");

        var item = Assert.Single((await ListAsync(head, $"/api/documents?studentId={_seed.Mehmet.Id}")).Items);

        Assert.Equal("Staj defteri", item.CategoryName);
        Assert.Equal((false, false, false), (item.CanReview, item.CanDelete, item.CanReplace));
        Assert.Equal(HttpStatusCode.OK,
            (await head.GetAsync($"/api/documents/archive-terms?studentId={_seed.Mehmet.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await head.GetAsync("/api/documents/archive-terms")).StatusCode);
    }

    // --- Yardımcılar ---

    private Task<HttpClient> Client(string user) => TestUsers.ClientForAsync(fixture.Factory, user);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, DocumentCategoryRequest request) =>
        client.PostAsJsonAsync("/api/document-categories", request, TestUsers.Json);

    private static async Task<DocumentCategoryDetail> CreateAsync(
        HttpClient advisor, string name, IReadOnlyList<int> students, DateOnly? opensOn = null, string? description = null)
    {
        var response = await PostAsync(advisor,
            new DocumentCategoryRequest(name, description, opensOn ?? Today, Today.AddDays(30), students));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentCategoryDetail>(TestUsers.Json))!;
    }

    private static async Task<List<StudentDocumentCategory>> StudentCategoriesAsync(HttpClient student) =>
        (await student.GetFromJsonAsync<List<StudentDocumentCategory>>("/api/student/document-categories", TestUsers.Json))!;

    private static async Task<DocumentList> ListAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentList>(TestUsers.Json))!;
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient student, int? categoryId, int? replaces = null)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(PdfBytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "belge.pdf");
        if (categoryId is not null)
        {
            form.Add(new StringContent(categoryId.Value.ToString()), "categoryId");
        }
        if (replaces is not null)
        {
            form.Add(new StringContent(replaces.Value.ToString()), "replacesDocumentId");
        }
        return student.PostAsync("/api/documents", form);
    }

    /// <summary>Belgeyi verilen günde yüklenmiş gibi doğrudan ekler (arşiv testleri için).</summary>
    private async Task<int> AddAsync(Student student, DocumentStatus status, DateOnly uploadedOn)
    {
        var stored = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(fixture.Factory.DocumentStoragePath);
        await File.WriteAllBytesAsync(Path.Combine(fixture.Factory.DocumentStoragePath, stored), PdfBytes);
        await using var db = fixture.CreateContext();
        var uploadedAt = uploadedOn == Today ? DateTime.UtcNow : uploadedOn.ToDateTime(new TimeOnly(9, 0));
        var document = new Document
        {
            StudentId = student.Id, Type = DocumentType.Other, Description = "Arşiv testi",
            OriginalFileName = "belge.pdf", StoredFileName = stored, ContentType = "application/pdf", SizeBytes = PdfBytes.Length,
            Status = status,
            ReviewedAt = status == DocumentStatus.Pending ? null : uploadedAt.AddDays(1),
            ReviewNote = status == DocumentStatus.CorrectionRequested ? "Düzeltin." : null,
            UploadedAt = uploadedAt
        };
        db.Documents.Add(document);
        await db.SaveChangesAsync();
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
        return new Seed(mehmet, elif, zeynep, a1, a2);
    }
}
