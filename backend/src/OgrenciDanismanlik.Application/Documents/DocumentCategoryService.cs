using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

/// <summary>Kategori formundaki öğrenci seçimi için danışmanın aktif öğrencileri (kısa).</summary>
public sealed record CategoryStudentOption(int Id, string StudentNumber, string FirstName, string LastName, int ClassYear);

public interface IDocumentCategoryService
{
    Task<ServiceResult<IReadOnlyList<DocumentCategoryItem>>> ListMineAsync(bool includeArchived = false, CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentCategoryDetail>> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<IReadOnlyList<CategoryStudentOption>>> StudentOptionsAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentCategoryDetail>> CreateAsync(DocumentCategoryRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentCategoryDetail>> UpdateAsync(int id, DocumentCategoryRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentCategoryDetail>> CloseAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentCategoryDetail>> ArchiveAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Öğrencinin aktif danışmanının ona açtığı, açık ya da yakında açılacak kategoriler.</summary>
    Task<ServiceResult<IReadOnlyList<StudentDocumentCategory>>> ListForStudentAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışmanın açtığı belge kategorileri (8.6). Yetki kuralları:
/// - Kategoriyi yalnızca sahibi olan danışman görür, düzenler, kapatır, siler; başka danışmanın kategorisi 403.
/// - Kategori yalnızca danışmanın AKTİF öğrencilerine açılabilir (IStudentAccessPolicy).
/// - Öğrenci yalnızca şu anki aktif danışmanının ona açtığı kategorileri görür; danışman değişince eskiler görünmez.
/// - Bölüm başkanı ve sistem yöneticisi kategori yönetmez (bölüm başkanı belgeleri kategori adıyla görür).
/// Kategori açılınca ya da öğrenci eklenince öğrencilere sistem içi bildirim gider (aynı SaveChanges içinde).
/// </summary>
public class DocumentCategoryService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAppClock clock,
    INotifier notifier) : IDocumentCategoryService
{
    public async Task<ServiceResult<IReadOnlyList<DocumentCategoryItem>>> ListMineAsync(
        bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<IReadOnlyList<DocumentCategoryItem>>();
        }
        var categories = await db.DocumentCategories.AsNoTracking()
            .Where(c => c.AdvisorId == advisorId && (includeArchived || !c.IsArchived))
            .Select(c => new CategoryRow(c, c.Students.Count,
                db.Documents.Where(d => d.DocumentCategoryId == c.Id).Select(d => d.StudentId).Distinct().Count(),
                db.Documents.Count(d => d.DocumentCategoryId == c.Id && d.Status == DocumentStatus.Pending),
                db.Documents.Count(d => d.DocumentCategoryId == c.Id)))
            .ToListAsync(cancellationToken);
        // Açık olanlar önce, sonra yakında açılacaklar, en son kapananlar; her grupta son güne göre
        var today = clock.Today;
        var items = categories.Select(r => ToItem(r, today))
            .OrderBy(i => i.State switch { DocumentCategoryState.Open => 0, DocumentCategoryState.Upcoming => 1, _ => 2 })
            .ThenBy(i => i.State == DocumentCategoryState.Closed ? -i.ClosesOn.DayNumber : i.ClosesOn.DayNumber)
            .ThenBy(i => i.Id)
            .ToList();
        return ServiceResult<IReadOnlyList<DocumentCategoryItem>>.Ok(items);
    }

    public async Task<ServiceResult<DocumentCategoryDetail>> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<DocumentCategoryDetail>();
        }
        var owned = await OwnedAsync(id, advisorId, tracking: false, cancellationToken);
        return owned.Failure ?? await DetailAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<IReadOnlyList<CategoryStudentOption>>> StudentOptionsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out _))
        {
            return Forbidden<IReadOnlyList<CategoryStudentOption>>();
        }
        var students = await accessPolicy.VisibleStudents().AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.ClassYear)
            .ThenBy(s => EF.Functions.Collate(s.LastName, StudentQueryService.TurkishCollation))
            .ThenBy(s => EF.Functions.Collate(s.FirstName, StudentQueryService.TurkishCollation))
            .ThenBy(s => s.StudentNumber)
            .Select(s => new CategoryStudentOption(s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear))
            .ToListAsync(cancellationToken);
        return ServiceResult<IReadOnlyList<CategoryStudentOption>>.Ok(students);
    }

    public async Task<ServiceResult<DocumentCategoryDetail>> CreateAsync(
        DocumentCategoryRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<DocumentCategoryDetail>();
        }
        var studentIds = (request.StudentIds ?? []).Distinct().ToList();
        if (DocumentCategoryRules.Validate(request.Name, request.Description, request.OpensOn, request.ClosesOn,
                studentIds.Count, clock.Today) is { } error)
        {
            return Fail<DocumentCategoryDetail>(ServiceError.Validation, error);
        }
        if (await CheckStudentsAsync(studentIds, new HashSet<int>(), cancellationToken) is { } denied)
        {
            return denied;
        }

        var now = clock.UtcNow;
        var category = new DocumentCategory
        {
            AdvisorId = advisorId,
            Name = DocumentRules.Normalize(request.Name)!,
            Description = DocumentRules.Normalize(request.Description),
            OpensOn = request.OpensOn,
            ClosesOn = request.ClosesOn,
            CreatedAt = now,
            Students = studentIds.Select(id => new DocumentCategoryStudent { StudentId = id, AddedAt = now }).ToList()
        };
        db.DocumentCategories.Add(category);
        await notifier.DocumentRequestedAsync(category, studentIds, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await DetailAsync(category.Id, cancellationToken);
    }

    public async Task<ServiceResult<DocumentCategoryDetail>> UpdateAsync(
        int id, DocumentCategoryRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<DocumentCategoryDetail>();
        }
        var (category, failure) = await OwnedAsync(id, advisorId, tracking: true, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (category!.ClosedAt is not null)
        {
            return Fail<DocumentCategoryDetail>(ServiceError.Conflict, "Kapatılmış kategori düzenlenemez.");
        }

        var studentIds = (request.StudentIds ?? []).Distinct().ToList();
        if (DocumentCategoryRules.Validate(request.Name, request.Description, request.OpensOn, request.ClosesOn,
                studentIds.Count, clock.Today, closesOnChanged: request.ClosesOn != category.ClosesOn) is { } error)
        {
            return Fail<DocumentCategoryDetail>(ServiceError.Validation, error);
        }
        var current = category.Students.Select(s => s.StudentId).ToHashSet();
        if (await CheckStudentsAsync(studentIds, current, cancellationToken) is { } denied)
        {
            return denied;
        }

        // Bildirimde yeni bilgiler (ad, tarihler) yazsın diye önce kategori güncellenir
        category.Name = DocumentRules.Normalize(request.Name)!;
        category.Description = DocumentRules.Normalize(request.Description);
        category.OpensOn = request.OpensOn;
        category.ClosesOn = request.ClosesOn;

        var incoming = studentIds.ToHashSet();
        foreach (var removed in category.Students.Where(s => !incoming.Contains(s.StudentId)).ToList())
        {
            category.Students.Remove(removed);
        }
        var now = clock.UtcNow;
        var added = studentIds.Where(sid => !current.Contains(sid)).ToList();
        foreach (var studentId in added)
        {
            category.Students.Add(new DocumentCategoryStudent { StudentId = studentId, AddedAt = now });
        }
        // Yalnızca yeni eklenen öğrencilere bildirim; mevcutlar zaten haberdar
        await notifier.DocumentRequestedAsync(category, added, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await DetailAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<DocumentCategoryDetail>> CloseAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<DocumentCategoryDetail>();
        }
        var (category, failure) = await OwnedAsync(id, advisorId, tracking: true, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (category!.ClosedAt is null)
        {
            category.ClosedAt = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return await DetailAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<DocumentCategoryDetail>> ArchiveAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<DocumentCategoryDetail>();
        }
        var (category, failure) = await OwnedAsync(id, advisorId, tracking: true, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (!category!.IsArchived || category.ClosedAt is null)
        {
            category.ClosedAt ??= clock.UtcNow;
            category.IsArchived = true;
            await db.SaveChangesAsync(cancellationToken);
        }
        return await DetailAsync(id, cancellationToken);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<bool>();
        }
        var (category, failure) = await OwnedAsync(id, advisorId, tracking: true, cancellationToken);
        if (failure is not null)
        {
            return ServiceResult<bool>.Fail(failure.Error!.Value, failure.Message!);
        }
        if (await db.Documents.AnyAsync(d => d.DocumentCategoryId == id, cancellationToken))
        {
            return Fail<bool>(ServiceError.Conflict, "Bu kategoriye belge yüklenmiş; silinemez, yalnızca kapatılabilir.");
        }
        db.DocumentCategoryStudents.RemoveRange(category!.Students);
        db.DocumentCategories.Remove(category);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<IReadOnlyList<StudentDocumentCategory>>> ListForStudentAsync(
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Student) || currentUser.StudentId is not { } studentId)
        {
            return Fail<IReadOnlyList<StudentDocumentCategory>>(ServiceError.Forbidden, "Bu liste yalnızca öğrenciler içindir.");
        }
        var today = clock.Today;
        var rows = await OpenForStudent(db, studentId, today)
            .OrderBy(c => c.ClosesOn).ThenBy(c => c.Id)
            .Select(c => new
            {
                Category = c,
                Documents = db.Documents
                    .Where(d => d.DocumentCategoryId == c.Id && d.StudentId == studentId)
                    .Select(d => new { d.Status, d.UploadedAt, HasReplacement = db.Documents.Any(r => r.ReplacesDocumentId == d.Id) })
                    .ToList()
            })
            .ToListAsync(cancellationToken);
        var items = rows.Select(r =>
        {
            var c = r.Category;
            var state = DocumentCategoryRules.StateOf(c.OpensOn, c.ClosesOn, c.ClosedAt, today);
            var status = DocumentCategoryRules.SubmissionStatus(r.Documents.Select(d => (d.Status, d.UploadedAt, d.HasReplacement)));
            return new StudentDocumentCategory(c.Id, c.Name, c.Description, c.OpensOn, c.ClosesOn, state, status,
                CanUpload: state == DocumentCategoryState.Open);
        }).ToList();
        return ServiceResult<IReadOnlyList<StudentDocumentCategory>>.Ok(items);
    }

    /// <summary>
    /// Öğrencinin görebileceği kategoriler: şu anki aktif danışmanınca ona açılmış, kapatılmamış ve son günü geçmemiş.
    /// Belge yüklemede de aynı sorgu kullanılır (açık mı ayrıca DocumentCategoryRules ile denetlenir).
    /// </summary>
    internal static IQueryable<DocumentCategory> OpenForStudent(IApplicationDbContext db, int studentId, DateOnly today) =>
        VisibleToStudent(db, studentId).Where(c => c.ClosedAt == null && c.ClosesOn >= today);

    /// <summary>Şu anki aktif danışmanın öğrenciye açtığı kategoriler (durumu ne olursa olsun).</summary>
    internal static IQueryable<DocumentCategory> VisibleToStudent(IApplicationDbContext db, int studentId) =>
        db.DocumentCategories.AsNoTracking()
            .Where(c => c.Students.Any(s => s.StudentId == studentId))
            .Where(c => db.AdvisorAssignments.Any(a => a.StudentId == studentId && a.EndDate == null && a.AdvisorId == c.AdvisorId));

    // --- Yardımcılar ---

    /// <summary>Yeni eklenen her öğrenci danışmanın aktif öğrencisi olmalı; kategoride zaten olanlar korunur.</summary>
    private async Task<ServiceResult<DocumentCategoryDetail>?> CheckStudentsAsync(
        IReadOnlyList<int> studentIds, IReadOnlySet<int> alreadyIn, CancellationToken cancellationToken)
    {
        var newIds = studentIds.Where(id => !alreadyIn.Contains(id)).ToList();
        if (newIds.Count == 0)
        {
            return null;
        }
        var visible = await accessPolicy.VisibleStudents()
            .Where(s => newIds.Contains(s.Id) && s.IsActive)
            .CountAsync(cancellationToken);
        return visible == newIds.Count
            ? null
            : Fail<DocumentCategoryDetail>(ServiceError.Forbidden, "Kategori yalnızca aktif danışmanı olduğunuz öğrencilere açılabilir.");
    }

    private async Task<(DocumentCategory? Category, ServiceResult<DocumentCategoryDetail>? Failure)> OwnedAsync(
        int id, int advisorId, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? db.DocumentCategories.Include(c => c.Students) : db.DocumentCategories.AsNoTracking();
        var category = await query.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (category is null)
        {
            return (null, Fail<DocumentCategoryDetail>(ServiceError.NotFound, "Kategori bulunamadı."));
        }
        return category.AdvisorId == advisorId
            ? (category, null)
            : (null, Fail<DocumentCategoryDetail>(ServiceError.Forbidden, "Bu kategori başka bir danışmana ait."));
    }

    private async Task<ServiceResult<DocumentCategoryDetail>> DetailAsync(int id, CancellationToken cancellationToken)
    {
        var row = await db.DocumentCategories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryRow(c, c.Students.Count,
                db.Documents.Where(d => d.DocumentCategoryId == c.Id).Select(d => d.StudentId).Distinct().Count(),
                db.Documents.Count(d => d.DocumentCategoryId == c.Id && d.Status == DocumentStatus.Pending),
                db.Documents.Count(d => d.DocumentCategoryId == c.Id)))
            .SingleAsync(cancellationToken);
        var advisorId = row.Category.AdvisorId;
        var students = await db.DocumentCategoryStudents.AsNoTracking()
            .Where(s => s.DocumentCategoryId == id)
            .Select(s => new
            {
                s.StudentId, s.Student.StudentNumber, s.Student.FirstName, s.Student.LastName, s.Student.ClassYear,
                IsActiveAdvisee = s.Student.IsActive
                    && db.AdvisorAssignments.Any(a => a.StudentId == s.StudentId && a.EndDate == null && a.AdvisorId == advisorId),
                Documents = db.Documents
                    .Where(d => d.DocumentCategoryId == id && d.StudentId == s.StudentId)
                    .Select(d => new { d.Status, d.UploadedAt, HasReplacement = db.Documents.Any(r => r.ReplacesDocumentId == d.Id) })
                    .ToList()
            })
            .ToListAsync(cancellationToken);
        var items = students
            .Select(s => new DocumentCategoryStudentItem(
                s.StudentId, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear,
                DocumentCategoryRules.SubmissionStatus(s.Documents.Select(d => (d.Status, d.UploadedAt, d.HasReplacement))),
                s.Documents.Count == 0 ? null : s.Documents.Max(d => d.UploadedAt),
                s.IsActiveAdvisee))
            // Yüklemeyenler önce (danışmanın takip edeceği), sonra sınıf ve numara
            .OrderBy(s => s.Status == CategorySubmissionStatus.NotSubmitted ? 0 : 1)
            .ThenBy(s => s.ClassYear).ThenBy(s => s.StudentNumber)
            .ToList();
        return ServiceResult<DocumentCategoryDetail>.Ok(new DocumentCategoryDetail(ToItem(row, clock.Today), items));
    }

    private static DocumentCategoryItem ToItem(CategoryRow r, DateOnly today)
    {
        var c = r.Category;
        var state = DocumentCategoryRules.StateOf(c.OpensOn, c.ClosesOn, c.ClosedAt, today);
        return new DocumentCategoryItem(c.Id, c.Name, c.Description, c.OpensOn, c.ClosesOn, c.ClosedAt, state,
            r.StudentCount, r.SubmittedCount, r.PendingCount, r.DocumentCount,
            CanEdit: c.ClosedAt is null && !c.IsArchived,
            CanClose: c.ClosedAt is null && state != DocumentCategoryState.Closed,
            CanDelete: r.DocumentCount == 0,
            IsArchived: c.IsArchived,
            CanArchive: !c.IsArchived && state == DocumentCategoryState.Closed);
    }

    private bool IsAdvisor(out int advisorId)
    {
        advisorId = currentUser.AdvisorId ?? 0;
        return currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is not null;
    }

    private static ServiceResult<T> Forbidden<T>() =>
        Fail<T>(ServiceError.Forbidden, "Belge kategorilerini yalnızca danışmanlar yönetebilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);

    private sealed record CategoryRow(DocumentCategory Category, int StudentCount, int SubmittedCount, int PendingCount, int DocumentCount);
}
