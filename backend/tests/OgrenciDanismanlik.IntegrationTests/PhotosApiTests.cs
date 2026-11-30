using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.IntegrationTests;

/// <summary>Öğrenci fotoğrafı (5.6): tür/boyut denetimi, korumalı sunum ve yetki.</summary>
[Collection(DatabaseCollection.Name)]
public class PhotosApiTests(TestDatabaseFixture fixture) : IAsyncLifetime
{
    private const string MyUrl = "/api/student/photo";

    // Gerçek fotoğraf değil: yalnızca imza baytları doğru olan sahte içerik
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 5, 6, 7, 8, 9];
    private static readonly byte[] PdfBytes = "%PDF-1.4\n%%EOF"u8.ToArray();

    private int _mehmetId;
    private int _zeynepId;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        await using var db = fixture.CreateContext();
        var bm = new Department { Code = "BM", Name = "Bilgisayar Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var ee = new Department { Code = "EE", Name = "Elektrik-Elektronik Mühendisliği", FacultyName = "Mühendislik Fakültesi" };
        var a1 = TestData.Advisor("A1", bm);
        var a2 = TestData.Advisor("A2", bm);
        var mehmet = TestData.Student("220201034", bm);
        var zeynep = TestData.Student("220201112", bm);
        db.AddRange(ee, a1, a2, mehmet, zeynep);
        db.AdvisorAssignments.AddRange(TestData.Assignment(mehmet, a1), TestData.Assignment(zeynep, a2));
        await db.SaveChangesAsync();
        _mehmetId = mehmet.Id;
        _zeynepId = zeynep.Id;

        await TestUsers.CreateAsync(fixture.Factory, "a1", Roles.Advisor, advisorId: a1.Id);
        await TestUsers.CreateAsync(fixture.Factory, "mehmet", Roles.Student, studentId: mehmet.Id);
        await TestUsers.CreateAsync(fixture.Factory, "zeynep", Roles.Student, studentId: zeynep.Id);
        await TestUsers.CreateAsync(fixture.Factory, "bolum.admin", Roles.DepartmentAdmin, departmentId: bm.Id);
        await TestUsers.CreateAsync(fixture.Factory, "ee.admin", Roles.DepartmentAdmin, departmentId: ee.Id);
        await TestUsers.CreateAsync(fixture.Factory, "sistem.admin", Roles.SystemAdmin);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Student_uploads_photo_and_reads_it_back_without_caching()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        var upload = await UploadAsync(client, "vesikalik.png", PngBytes);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        var response = await client.GetAsync(MyUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(PngBytes, await response.Content.ReadAsByteArrayAsync());
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.True(response.Headers.CacheControl.Private);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));

        var form = (await client.GetFromJsonAsync<InfoFormResponse>("/api/student/info-form", TestUsers.Json))!;
        Assert.NotNull(form.PhotoUploadedAt);
    }

    [Fact]
    public async Task Type_comes_from_the_content_not_the_file_name()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");

        // .png adlı ama içeriği JPEG: JPEG olarak saklanır
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(client, "foto.png", JpegBytes)).StatusCode);
        Assert.Equal("image/jpeg", (await client.GetAsync(MyUrl)).Content.Headers.ContentType!.MediaType);

        // .jpg adlı ama içeriği PDF: reddedilir
        var pdf = await UploadAsync(client, "foto.jpg", PdfBytes);
        Assert.Equal(HttpStatusCode.BadRequest, pdf.StatusCode);
        Assert.Contains("JPG veya PNG", await pdf.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Photos_over_2_mb_and_empty_files_are_rejected()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        var big = new byte[PhotoRules.MaxBytes + 1];
        PngBytes.CopyTo(big, 0);

        var tooBig = await UploadAsync(client, "buyuk.png", big);
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
        Assert.Contains("2 MB", await tooBig.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, "bos.png", [])).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.False(await db.StudentPhotos.AnyAsync());
    }

    [Fact]
    public async Task Replacing_the_photo_deletes_the_old_file_and_deleting_removes_it()
    {
        var client = await TestUsers.ClientForAsync(fixture.Factory, "mehmet");
        await UploadAsync(client, "a.png", PngBytes);
        var firstFile = await StoredPathAsync();

        await UploadAsync(client, "b.jpg", JpegBytes);
        var secondFile = await StoredPathAsync();

        Assert.NotEqual(firstFile, secondFile);
        Assert.False(File.Exists(firstFile));
        Assert.True(File.Exists(secondFile));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(MyUrl)).StatusCode);
        Assert.False(File.Exists(secondFile));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(MyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(MyUrl)).StatusCode);
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("bolum.admin")]
    public async Task Advisor_and_department_admin_see_the_photo_and_the_view_is_audited(string user)
    {
        await UploadAsync(await TestUsers.ClientForAsync(fixture.Factory, "mehmet"), "a.png", PngBytes);
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        var response = await client.GetAsync($"/api/students/{_mehmetId}/photo");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(PngBytes, await response.Content.ReadAsByteArrayAsync());
        await using var db = fixture.CreateContext();
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditActions.StudentViewed
            && l.Details == "Fotoğraf" && l.EntityId == _mehmetId.ToString()));
    }

    [Theory]
    [InlineData("a1")]           // başka danışmanın öğrencisi (Zeynep A2'nin)
    [InlineData("ee.admin")]     // başka bölümün başkanı
    [InlineData("sistem.admin")]
    [InlineData("mehmet")]       // başka öğrenci
    public async Task Others_cannot_see_the_photo(string user)
    {
        await UploadAsync(await TestUsers.ClientForAsync(fixture.Factory, "zeynep"), "z.png", PngBytes);
        var client = await TestUsers.ClientForAsync(fixture.Factory, user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{_zeynepId}/photo")).StatusCode);
    }

    [Fact]
    public async Task Only_students_upload_and_unknown_student_is_not_found()
    {
        var advisor = await TestUsers.ClientForAsync(fixture.Factory, "a1");

        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(advisor, "a.png", PngBytes)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await advisor.DeleteAsync(MyUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await advisor.GetAsync("/api/students/999999/photo")).StatusCode);
        // Fotoğrafı olmayan kendi öğrencisi: 404
        Assert.Equal(HttpStatusCode.NotFound, (await advisor.GetAsync($"/api/students/{_mehmetId}/photo")).StatusCode);
    }

    [Fact]
    public async Task Photo_is_not_served_from_a_public_address()
    {
        await UploadAsync(await TestUsers.ClientForAsync(fixture.Factory, "mehmet"), "a.png", PngBytes);
        var name = Path.GetFileName(await StoredPathAsync());
        var anonymous = fixture.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/students/{_mehmetId}/photo")).StatusCode);
        foreach (var url in new[] { $"/uploads/{name}", $"/{name}" })
        {
            Assert.NotEqual(HttpStatusCode.OK, (await anonymous.GetAsync(url)).StatusCode);
        }
    }

    private async Task<string> StoredPathAsync()
    {
        await using var db = fixture.CreateContext();
        var stored = await db.StudentPhotos.Where(p => p.StudentId == _mehmetId).Select(p => p.StoredName).SingleAsync();
        return Path.Combine(fixture.Factory.DocumentStoragePath, stored);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string fileName, byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(file, "File", fileName);
        return client.PutAsync(MyUrl, content);
    }
}
