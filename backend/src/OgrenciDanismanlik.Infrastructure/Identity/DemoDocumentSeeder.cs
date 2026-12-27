using System.Text;
using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Documents;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Identity;

/// <summary>
/// YALNIZCA GELİŞTİRME İÇİN: örnek kayıt yazılan danışmanların öğrencilerine tasarım 14'teki gibi birkaç kurgusal belge ve
/// açık belge kategorileri ekler (8.6: biri yükledi, diğerleri yüklemedi). Üç okuyan öğrencisi olmayan danışman atlanır.
/// Dosyalar kodda üretilir ("Örnek belge - gerçek veri değildir" yazan tek sayfalık PDF ve 1x1 PNG); gerçek belge içermez.
/// </summary>
internal static class DemoDocumentSeeder
{
    /// <summary>1x1 piksel gri PNG.</summary>
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAAAAAA6fptVAAAACklEQVR4nGO4BwAA2ADX4K8MXgAAAABJRU5ErkJggg==");

    public static async Task<int> SeedAsync(
        AppDbContext db, IDocumentStorage storage, IAppClock clock, IReadOnlyList<DemoAdvisor> advisors)
    {
        if (await db.Documents.AnyAsync())
        {
            return 0;
        }
        var count = 0;
        foreach (var advisor in advisors)
        {
            count += await SeedAdvisorAsync(db, storage, clock, advisor);
        }
        return count;
    }

    private static async Task<int> SeedAdvisorAsync(AppDbContext db, IDocumentStorage storage, IAppClock clock, DemoAdvisor demo)
    {
        var advisor = demo.Advisor;
        var picker = new DemoStudentPicker(demo.Students.Where(s => s.IsStudying));
        // Staj belgeleri üst sınıf öğrencilerine
        var firstStudent = picker.Next(_ => true);
        var secondStudent = picker.Next(s => s.ClassYear >= 3) ?? picker.Next(_ => true);
        var thirdStudent = picker.Next(s => s.ClassYear >= 3) ?? picker.Next(_ => true);
        if (firstStudent is null || secondStudent is null || thirdStudent is null)
        {
            return 0;
        }
        var (first, second, third) = (firstStudent.Id, secondStudent.Id, thirdStudent.Id);
        var studentIds = new[] { first, second, third };

        var now = clock.UtcNow;
        async Task<Document> New(int studentId, string fileName, DocumentType type, string? description, int daysAgo,
            DocumentStatus status = DocumentStatus.Pending, string? note = null)
        {
            var isPng = fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            var bytes = isPng ? TinyPng : SamplePdf(fileName);
            var (stored, written) = await storage.SaveAsync(new MemoryStream(bytes));
            return new Document
            {
                StudentId = studentId,
                Type = type,
                Description = description,
                OriginalFileName = fileName,
                StoredFileName = stored,
                ContentType = isPng ? "image/png" : "application/pdf",
                SizeBytes = written,
                Status = status,
                ReviewNote = note,
                ReviewedByAdvisorId = status == DocumentStatus.Pending ? null : advisor.Id,
                ReviewedAt = status == DocumentStatus.Pending ? null : now.AddDays(-daysAgo + 1),
                UploadedAt = now.AddDays(-daysAgo)
            };
        }

        var documents = new List<Document>
        {
            await New(first, "ders_kaydi_dilekce.pdf", DocumentType.Petition, "Ders kaydı yenileme dilekçesi", 60, DocumentStatus.Reviewed),
            await New(first, "calisma_plani.pdf", DocumentType.Other, "Haftalık çalışma planı", 1),
            await New(first, "muafiyet_talebi.png", DocumentType.CourseExemption, null, 20, DocumentStatus.CorrectionRequested,
                "Önceki okulunuzun onaylı transkript sayfası eksik; lütfen ekleyip yeniden gönderin."),
            await New(second, "staj_kabul_yazisi.pdf", DocumentType.Internship, "Yaz stajı kabul yazısı", 2)
        };

        // Danışmanın açtığı kategoriler: "Staj defteri" ve "Ders kayıt formu"
        var today = clock.Today;
        var category = new DocumentCategory
        {
            AdvisorId = advisor.Id,
            Name = "Staj defteri",
            Description = "Yaz stajı defterinizi kurum onay sayfasıyla birlikte yükleyin.",
            OpensOn = today.AddDays(-12),
            ClosesOn = today.AddDays(20),
            CreatedAt = now.AddDays(-12),
            Students = studentIds.Select(id => new DocumentCategoryStudent { StudentId = id, AddedAt = now.AddDays(-12) }).ToList()
        };
        var registrationCategory = new DocumentCategory
        {
            AdvisorId = advisor.Id,
            Name = "Ders kayıt formu",
            Description = "Dönem başı imzalı ders kayıt formunu PDF olarak yükleyin.",
            OpensOn = today.AddDays(-5),
            ClosesOn = today.AddDays(15),
            CreatedAt = now.AddDays(-5),
            Students = studentIds.Select(id => new DocumentCategoryStudent { StudentId = id, AddedAt = now.AddDays(-5) }).ToList()
        };
        db.DocumentCategories.AddRange(category, registrationCategory);
        await db.SaveChangesAsync();

        // Düzeltme istenen ve yerine yenisi gönderilen belge (kategoriye yüklendi)
        var original = await New(third, "staj_defteri.pdf", DocumentType.Category, null, 10, DocumentStatus.CorrectionRequested,
            "Kurum onay sayfası imzasız.");
        original.DocumentCategoryId = category.Id;
        db.Documents.AddRange(documents);
        db.Documents.Add(original);
        await db.SaveChangesAsync();

        var replacement = await New(third, "staj_defteri_imzali.pdf", DocumentType.Category, null, 3);
        replacement.ReplacesDocumentId = original.Id;
        replacement.DocumentCategoryId = category.Id;
        db.Documents.Add(replacement);
        await db.SaveChangesAsync();
        return documents.Count + 2;
    }

    /// <summary>"Örnek belge - gerçek veri değildir" yazan, geçerli yapıda tek sayfalık PDF.</summary>
    private static byte[] SamplePdf(string title)
    {
        var text = $"Ornek belge - gercek veri degildir ({Ascii(title)})";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            null,
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
        };
        var stream = $"BT /F1 16 Tf 72 760 Td ({text}) Tj ET";
        objects[3] = $"<< /Length {stream.Length} >>\nstream\n{stream}\nendstream";

        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            pdf.Append($"{offset:D10} 00000 n \n");
        }
        pdf.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static string Ascii(string text) =>
        new(text.Select(c => c is >= ' ' and <= '~' && c is not '(' and not ')' and not '\\' ? c : '_').ToArray());
}
