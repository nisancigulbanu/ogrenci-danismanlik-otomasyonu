using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Notifications;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Documents;

public interface IDocumentService
{
    Task<ServiceResult<DocumentList>> ListAsync(
        DocumentView view, int? studentId, int page, int pageSize, DocumentListFilter? filter = null,
        CancellationToken cancellationToken = default);

    /// <summary>Arşivde belgesi olan geçmiş dönemler (yeniden eskiye), arşiv sekmesindeki dönem seçici için.</summary>
    Task<ServiceResult<IReadOnlyList<DocumentArchiveTerm>>> ArchiveTermsAsync(int? studentId, CancellationToken cancellationToken = default);

    Task<ServiceResult<DocumentItem>> UploadAsync(
        DocumentUploadRequest request, DocumentUpload file, CancellationToken cancellationToken = default);

    Task<ServiceResult<DocumentFile>> OpenFileAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<DocumentItem>> ReviewAsync(int id, ReviewDocumentRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Belge yükleme ve inceleme (rapor F10, Senaryo 4). Yetki kuralları:
/// - Öğrenci yalnızca kendi belgelerini yükler, görür, indirir; yalnızca incelenmemiş belgesini siler.
/// - Danışman yalnızca kendisine AKTİF atanmış öğrencilerin belgelerini (önceki dönemler dahil) görür, indirir, inceler.
/// - Bölüm yetkilisi öğrenci detayından kendi bölümündeki öğrencinin belgelerini salt okunur görür; sistem yöneticisi görmez.
/// - 8.6: öğrenci danışmanının açtığı kategoriye ya da "Diğer"e yükler; geçmiş dönemin işi bitmiş belgeleri arşivdedir.
/// Dosya türü ve boyutu DocumentRules ile sunucuda denetlenir; dosyalar IDocumentStorage ile diskte tutulur.
/// </summary>
public class DocumentService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IDocumentStorage storage,
    IAuditLogger audit,
    IAppClock clock,
    INotifier notifier,
    ILogger<DocumentService> logger) : IDocumentService
{
    private const int MaxPageSize = 50;

    public async Task<ServiceResult<DocumentList>> ListAsync(
        DocumentView view, int? studentId, int page, int pageSize, DocumentListFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        filter ??= new DocumentListFilter();
        var (scope, failure) = await ScopeAsync<DocumentList>(studentId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }

        var archive = await ArchiveContextAsync(cancellationToken);
        switch (filter.Scope)
        {
            case DocumentScope.Current:
                scope = scope!.Where(IsCurrent(archive.CurrentTermStartUtc));
                break;
            case DocumentScope.Archive:
                scope = scope!.Where(IsArchivedExpr(archive.CurrentTermStartUtc));
                if (filter.AcademicYear is not null || filter.Season is not null)
                {
                    if (!AvailabilityTermRules.IsValidAcademicYear(filter.AcademicYear) || filter.Season is not { } season
                        || !AvailabilityTermRules.IsProgramSeason(season))
                    {
                        return Fail<DocumentList>(ServiceError.Validation, "Geçerli bir dönem seçin (ör. 2025-2026 güz).");
                    }
                    var (from, to) = AvailabilityTermRules.Span(new AvailabilityTermKey(filter.AcademicYear!, season), archive.KnownTerms);
                    var (fromUtc, toUtc) = (ToUtc(from), ToUtc(to.AddDays(1)));
                    scope = scope.Where(d => d.UploadedAt >= fromUtc && d.UploadedAt < toUtc);
                }
                break;
        }
        if (filter.CategoryId is { } categoryId)
        {
            scope = scope!.Where(d => d.DocumentCategoryId == categoryId);
        }
        if (filter.Type is { } type)
        {
            scope = scope!.Where(d => d.Type == type);
        }

        var query = view switch
        {
            DocumentView.Pending => scope!.Where(d => d.Status == DocumentStatus.Pending).OrderBy(d => d.UploadedAt).ThenBy(d => d.Id),
            DocumentView.Reviewed => scope!.Where(d => d.Status != DocumentStatus.Pending)
                .OrderByDescending(d => d.UploadedAt).ThenByDescending(d => d.Id),
            _ => scope!.OrderByDescending(d => d.UploadedAt).ThenByDescending(d => d.Id)
        };

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var total = await query.CountAsync(cancellationToken);
        var rows = await Project(query.Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(cancellationToken);

        var isStudent = IsStudent(out var sid);
        var pending = isStudent ? await PendingCountAsync(sid, cancellationToken) : 0;
        return ServiceResult<DocumentList>.Ok(new DocumentList(
            rows.Select(r => ToItem(r, archive.CurrentTermStartUtc)).ToList(), total, page, pageSize,
            CanUpload: isStudent && DocumentRules.CanOpenNewPending(pending), pending, DocumentRules.MaxPendingPerStudent));
    }

    public async Task<ServiceResult<IReadOnlyList<DocumentArchiveTerm>>> ArchiveTermsAsync(
        int? studentId, CancellationToken cancellationToken = default)
    {
        var (scope, failure) = await ScopeAsync<IReadOnlyList<DocumentArchiveTerm>>(studentId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        var archive = await ArchiveContextAsync(cancellationToken);
        var uploads = await scope!.Where(IsArchivedExpr(archive.CurrentTermStartUtc))
            .Select(d => d.UploadedAt).Distinct().ToListAsync(cancellationToken);
        var terms = uploads
            .Select(u => AvailabilityTermRules.ForDate(LocalDate(u), archive.KnownTerms))
            .Distinct()
            .OrderByDescending(AvailabilityTermRules.Order)
            .Select(t => new DocumentArchiveTerm(t.AcademicYear, t.Season, t.Label))
            .ToList();
        return ServiceResult<IReadOnlyList<DocumentArchiveTerm>>.Ok(terms);
    }

    public async Task<ServiceResult<DocumentItem>> UploadAsync(
        DocumentUploadRequest request, DocumentUpload file, CancellationToken cancellationToken = default)
    {
        if (!IsStudent(out var studentId))
        {
            return Fail<DocumentItem>(ServiceError.Forbidden, "Belgeyi yalnızca öğrenciler yükleyebilir.");
        }

        // Düzeltilmiş sürüm: önceki belge öğrencinin kendisinin olmalı ve "düzeltme istendi" durumunda olmalı; tür ve
        // kategori ondan alınır (kategori kapanmış olsa da düzeltme gönderilebilir, düzeltmeyi danışman istemiştir)
        var type = request.Type;
        int? categoryId = null;
        if (request.ReplacesDocumentId is { } replacesId)
        {
            var previous = await db.Documents.AsNoTracking()
                .Where(d => d.Id == replacesId)
                .Select(d => new { d.StudentId, d.Status, d.Type, d.DocumentCategoryId, HasReplacement = db.Documents.Any(r => r.ReplacesDocumentId == d.Id) })
                .SingleOrDefaultAsync(cancellationToken);
            if (previous is null)
            {
                return Fail<DocumentItem>(ServiceError.NotFound, "Düzeltilecek belge bulunamadı.");
            }
            if (previous.StudentId != studentId)
            {
                return Fail<DocumentItem>(ServiceError.Forbidden, "Bu belgeye erişim yetkiniz yok.");
            }
            if (!DocumentRules.CanReplace(previous.Status, previous.HasReplacement))
            {
                return Fail<DocumentItem>(ServiceError.Conflict,
                    "Düzeltilmiş sürüm yalnızca \"düzeltme istendi\" durumundaki ve henüz yenisi gönderilmemiş belgeye yüklenebilir.");
            }
            type = previous.Type;
            categoryId = previous.DocumentCategoryId;
        }
        else if (request.CategoryId is { } requestedCategoryId)
        {
            // Kategori: öğrencinin şu anki aktif danışmanınca ona açılmış olmalı (değilse yok sayılır: 404) ve bugün açık olmalı
            var category = await DocumentCategoryService.VisibleToStudent(db, studentId)
                .Where(c => c.Id == requestedCategoryId)
                .Select(c => new { c.OpensOn, c.ClosesOn, c.ClosedAt })
                .SingleOrDefaultAsync(cancellationToken);
            if (category is null)
            {
                return Fail<DocumentItem>(ServiceError.NotFound, "Belge kategorisi bulunamadı ya da size açık değil.");
            }
            var state = DocumentCategoryRules.StateOf(category.OpensOn, category.ClosesOn, category.ClosedAt, clock.Today);
            if (DocumentCategoryRules.ValidateUpload(state) is { } categoryError)
            {
                return Fail<DocumentItem>(ServiceError.Validation, categoryError);
            }
            type = DocumentType.Category;
            categoryId = requestedCategoryId;
        }
        else if (DocumentRules.ValidateNewUploadType(type) is { } typeError)
        {
            return Fail<DocumentItem>(ServiceError.Validation, typeError);
        }

        if (DocumentRules.ValidateDetails(type, request.Description) is { } detailError)
        {
            return Fail<DocumentItem>(ServiceError.Validation, detailError);
        }
        if (!DocumentRules.CanOpenNewPending(await PendingCountAsync(studentId, cancellationToken)))
        {
            return Fail<DocumentItem>(ServiceError.Validation,
                $"İncelenmeyi bekleyen en fazla {DocumentRules.MaxPendingPerStudent} belgeniz olabilir. Danışmanınızın incelemesini bekleyin.");
        }

        // Dosya türü imzadan bulunur; uzantı ve boyut ayrıca denetlenir
        var header = new byte[DocumentRules.HeaderLength];
        var read = await file.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var kind = DocumentRules.DetectFileKind(header.AsSpan(0, read));
        if (DocumentRules.ValidateFile(file.FileName, file.Length, kind) is { } fileError)
        {
            return Fail<DocumentItem>(ServiceError.Validation, fileError);
        }
        file.Content.Seek(0, SeekOrigin.Begin);

        var (storedName, written) = await storage.SaveAsync(file.Content, cancellationToken);
        if (written != file.Length || written > DocumentRules.MaxFileBytes)
        {
            storage.Delete(storedName);
            return Fail<DocumentItem>(ServiceError.Validation, "Dosya eksik veya hatalı alındı. Lütfen tekrar yükleyin.");
        }

        var document = new Document
        {
            StudentId = studentId,
            ReplacesDocumentId = request.ReplacesDocumentId,
            Type = type,
            DocumentCategoryId = categoryId,
            Description = DocumentRules.Normalize(request.Description),
            OriginalFileName = DocumentRules.SafeDisplayName(file.FileName),
            StoredFileName = storedName,
            ContentType = DocumentRules.ContentTypeOf(kind!.Value),
            SizeBytes = written,
            Status = DocumentStatus.Pending,
            UploadedAt = clock.UtcNow
        };
        db.Documents.Add(document);
        // Danışmana "yeni belge" bildirimi (Senaryo 4 adım 2), belgeyle aynı SaveChanges içinde
        await notifier.DocumentUploadedAsync(document, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Kayıt olmadıysa diskteki dosya da kalmasın
            storage.Delete(storedName);
            if (request.ReplacesDocumentId is null)
            {
                throw;
            }
            // Aynı belgeye aynı anda iki düzeltilmiş sürüm (UX_Documents_Replaces)
            return Fail<DocumentItem>(ServiceError.Conflict, "Bu belgenin düzeltilmiş sürümü az önce gönderildi.");
        }

        return await LoadItemAsync(document.Id, cancellationToken);
    }

    public async Task<ServiceResult<DocumentFile>> OpenFileAsync(int id, CancellationToken cancellationToken = default)
    {
        var (document, failure) = await FindAccessibleAsync<DocumentFile>(id, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        var stream = storage.OpenRead(document!.StoredFileName);
        if (stream is null)
        {
            logger.LogError("Belge {DocumentId} için dosya diskte bulunamadı.", document.Id);
            return Fail<DocumentFile>(ServiceError.NotFound, "Belgenin dosyası bulunamadı.");
        }

        // Öğrenci verisinin görüntülenmesi loglanır (KVKK); dosya adı yazılmaz
        await audit.LogAsync(AuditActions.DocumentDownloaded, currentUser.UserId, nameof(Document), document.Id.ToString(),
            details: $"StudentId={document.StudentId}", cancellationToken: cancellationToken);
        return ServiceResult<DocumentFile>.Ok(new DocumentFile(stream, document.ContentType, document.OriginalFileName));
    }

    public async Task<ServiceResult<DocumentItem>> ReviewAsync(
        int id, ReviewDocumentRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Fail<DocumentItem>(ServiceError.Forbidden, "Belgeyi yalnızca öğrencinin danışmanı inceleyebilir.");
        }
        if (DocumentRules.ValidateReview(request.Status, request.Note) is { } error)
        {
            return Fail<DocumentItem>(ServiceError.Validation, error);
        }
        var (document, failure) = await FindAccessibleAsync<DocumentItem>(id, cancellationToken, tracking: true);
        if (failure is not null)
        {
            return failure;
        }
        if (!DocumentRules.CanReview(document!.Status))
        {
            return Fail<DocumentItem>(ServiceError.Conflict, "Bu belge zaten incelenmiş.");
        }

        document.Status = request.Status;
        document.ReviewNote = DocumentRules.Normalize(request.Note);
        document.ReviewedByAdvisorId = advisorId;
        document.ReviewedAt = clock.UtcNow;
        await notifier.DocumentReviewedAsync(document, cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail<DocumentItem>(ServiceError.Conflict, "Belge bu sırada değiştirildi. Sayfayı yenileyip tekrar deneyin.");
        }

        return await LoadItemAsync(document.Id, cancellationToken);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsStudent(out var studentId))
        {
            return Fail<bool>(ServiceError.Forbidden, "Belgeyi yalnızca yükleyen öğrenci geri çekebilir.");
        }
        var (document, failure) = await FindAccessibleAsync<bool>(id, cancellationToken, tracking: true);
        if (failure is not null)
        {
            return failure;
        }
        if (!DocumentRules.CanDelete(document!.Status, document.StudentId == studentId))
        {
            return Fail<bool>(ServiceError.Conflict, "İncelenmiş belge silinemez.");
        }

        // Önce kayıt silinir (audit interceptor silmeyi yazar), sonra dosya
        db.Documents.Remove(document);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail<bool>(ServiceError.Conflict, "Belge bu sırada incelendi; artık silinemez.");
        }
        try
        {
            storage.Delete(document.StoredFileName);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Silinen belge {DocumentId} için dosya diskten silinemedi.", document.Id);
        }
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>
    /// Kullanıcının görebileceği belgeler: öğrenci kendisininkileri, danışman aktif öğrencilerininkileri, bölüm yetkilisi
    /// yalnızca öğrenci detayından (studentId ile) tek öğrencininkileri. studentId verilirse erişim ayrıca denetlenir.
    /// </summary>
    private async Task<(IQueryable<Document>? Scope, ServiceResult<T>? Failure)> ScopeAsync<T>(
        int? studentId, CancellationToken cancellationToken)
    {
        IQueryable<Document> scope;
        if (IsStudent(out var ownStudentId))
        {
            scope = db.Documents.AsNoTracking().Where(d => d.StudentId == ownStudentId);
        }
        else if (IsAdvisor(out _))
        {
            var visible = accessPolicy.VisibleStudents();
            scope = db.Documents.AsNoTracking().Where(d => visible.Any(s => s.Id == d.StudentId));
        }
        else if (IsDepartmentAdmin() && studentId is not null)
        {
            // Bölüm yetkilisi yalnızca öğrenci detayından, tek öğrencinin belgelerini salt okunur görür (bölüm sınırı aşağıda)
            scope = db.Documents.AsNoTracking();
        }
        else
        {
            return (null, Fail<T>(ServiceError.Forbidden, "Belgeleri yalnızca öğrenciler ve danışmanlar görebilir."));
        }

        if (studentId is { } filter)
        {
            if (await CheckStudentAccessAsync<T>(filter, cancellationToken) is { } denied)
            {
                return (null, denied);
            }
            scope = scope.Where(d => d.StudentId == filter);
        }
        return (scope, null);
    }

    /// <summary>Arşiv için bugünün dönemi ve başlangıcı (UTC). Dönem kuralı 8.5'teki gibi: OBİS dönemi, yoksa ay kuralı.</summary>
    private async Task<ArchiveContext> ArchiveContextAsync(CancellationToken cancellationToken)
    {
        var known = await AvailabilityService.LoadKnownTermsAsync(db, cancellationToken);
        var current = AvailabilityTermRules.ForDate(clock.Today, known);
        var (start, _) = AvailabilityTermRules.Span(current, known);
        return new ArchiveContext(known, ToUtc(start));
    }

    /// <summary>İşi bitmiş (incelendi ya da yenisi gönderilmiş düzeltme) ve bu dönemden önce yüklenmiş: arşivde.</summary>
    private Expression<Func<Document, bool>> IsArchivedExpr(DateTime currentTermStartUtc) =>
        d => d.UploadedAt < currentTermStartUtc
            && (d.Status == DocumentStatus.Reviewed
                || (d.Status == DocumentStatus.CorrectionRequested && db.Documents.Any(r => r.ReplacesDocumentId == d.Id)));

    /// <summary>Arşivde olmayan: bu dönemin belgeleri ve işi bitmemiş eski belgeler (bekleyen, düzeltme beklenen).</summary>
    private Expression<Func<Document, bool>> IsCurrent(DateTime currentTermStartUtc) =>
        d => d.UploadedAt >= currentTermStartUtc
            || d.Status == DocumentStatus.Pending
            || (d.Status == DocumentStatus.CorrectionRequested && !db.Documents.Any(r => r.ReplacesDocumentId == d.Id));

    private DateTime ToUtc(DateOnly localDate) =>
        TimeZoneInfo.ConvertTimeToUtc(localDate.ToDateTime(TimeOnly.MinValue), clock.TimeZone);

    private DateOnly LocalDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.TimeZone));

    /// <summary>
    /// Belgeyi bulur; öğrenci yalnızca kendisininkine, danışman yalnızca aktif öğrencisininkine, bölüm yetkilisi kendi
    /// bölümündekine erişir. İnceleme ve silme ayrıca rolü kendisi denetler (bölüm yetkilisi yalnızca görüntüler).
    /// </summary>
    private async Task<(Document? Document, ServiceResult<T>? Failure)> FindAccessibleAsync<T>(
        int id, CancellationToken cancellationToken, bool tracking = false)
    {
        if (!IsStudent(out _) && !IsAdvisor(out _) && !IsDepartmentAdmin())
        {
            return (null, Fail<T>(ServiceError.Forbidden, "Belgeleri yalnızca öğrenciler ve danışmanlar görebilir."));
        }
        var documents = tracking ? db.Documents : db.Documents.AsNoTracking();
        var document = await documents.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);
        if (document is null)
        {
            return (null, Fail<T>(ServiceError.NotFound, "Belge bulunamadı."));
        }
        var denied = await CheckStudentAccessAsync<T>(document.StudentId, cancellationToken);
        return denied is null ? (document, null) : (null, denied);
    }

    private async Task<ServiceResult<T>?> CheckStudentAccessAsync<T>(int studentId, CancellationToken cancellationToken) =>
        await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.NotFound => Fail<T>(ServiceError.NotFound, "Öğrenci bulunamadı."),
            StudentAccessResult.Forbidden => Fail<T>(ServiceError.Forbidden, "Bu belgeye erişim yetkiniz yok."),
            _ => null
        };

    private Task<int> PendingCountAsync(int studentId, CancellationToken cancellationToken) =>
        db.Documents.CountAsync(d => d.StudentId == studentId && d.Status == DocumentStatus.Pending, cancellationToken);

    private async Task<ServiceResult<DocumentItem>> LoadItemAsync(int id, CancellationToken cancellationToken)
    {
        var row = await Project(db.Documents.AsNoTracking().Where(d => d.Id == id)).SingleAsync(cancellationToken);
        var archive = await ArchiveContextAsync(cancellationToken);
        return ServiceResult<DocumentItem>.Ok(ToItem(row, archive.CurrentTermStartUtc));
    }

    private IQueryable<DocumentRow> Project(IQueryable<Document> query) =>
        query.Select(d => new DocumentRow(
            d,
            d.Student.StudentNumber,
            d.Student.FirstName,
            d.Student.LastName,
            d.DocumentCategory == null ? null : d.DocumentCategory.Name,
            d.ReviewedByAdvisor == null ? null : d.ReviewedByAdvisor.Title + " " + d.ReviewedByAdvisor.FirstName + " " + d.ReviewedByAdvisor.LastName,
            d.ReplacesDocument == null ? null : d.ReplacesDocument.OriginalFileName,
            db.Documents.Where(r => r.ReplacesDocumentId == d.Id).Select(r => (int?)r.Id).FirstOrDefault()));

    private DocumentItem ToItem(DocumentRow row, DateTime currentTermStartUtc)
    {
        var d = row.Document;
        var hasReplacement = row.ReplacedById is not null;
        var isOwner = IsStudent(out var studentId) && d.StudentId == studentId;
        return new DocumentItem(
            d.Id, d.StudentId, row.StudentNumber, row.FirstName, row.LastName,
            d.Type, d.DocumentCategoryId, row.CategoryName, d.Description, d.OriginalFileName, d.ContentType, d.SizeBytes, d.UploadedAt,
            d.Status, DocumentRules.EffectiveStatus(d.Status, hasReplacement),
            d.ReviewNote, row.ReviewedByName, d.ReviewedAt,
            d.ReplacesDocumentId, row.ReplacesFileName, row.ReplacedById,
            CanReview: IsAdvisor(out _) && DocumentRules.CanReview(d.Status),
            CanDelete: DocumentRules.CanDelete(d.Status, isOwner),
            CanReplace: isOwner && DocumentRules.CanReplace(d.Status, hasReplacement),
            IsArchived: DocumentCategoryRules.IsArchived(LocalDate(d.UploadedAt), LocalDate(currentTermStartUtc), d.Status, hasReplacement));
    }

    private bool IsStudent(out int studentId)
    {
        studentId = currentUser.StudentId ?? 0;
        return currentUser.IsInRole(Roles.Student) && currentUser.StudentId is not null;
    }

    private bool IsAdvisor(out int advisorId)
    {
        advisorId = currentUser.AdvisorId ?? 0;
        return currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is not null;
    }

    private bool IsDepartmentAdmin() => currentUser.IsInRole(Roles.DepartmentAdmin) && currentUser.DepartmentId is not null;

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);

    private sealed record ArchiveContext(IReadOnlyList<TermPeriod> KnownTerms, DateTime CurrentTermStartUtc);

    private sealed record DocumentRow(
        Document Document, string StudentNumber, string FirstName, string LastName, string? CategoryName,
        string? ReviewedByName, string? ReplacesFileName, int? ReplacedById);
}
