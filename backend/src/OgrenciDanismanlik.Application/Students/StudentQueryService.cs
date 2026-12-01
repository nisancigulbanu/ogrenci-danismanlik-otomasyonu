using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Alerts;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Curricula;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Scholarships;
using OgrenciDanismanlik.Application.Terms;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Students;

public interface IStudentQueryService
{
    Task<ServiceResult<PagedResult<StudentListItem>>> ListAsync(StudentListQuery query, CancellationToken cancellationToken = default);
    Task<ServiceResult<StudentDetail>> GetDetailAsync(int studentId, CancellationToken cancellationToken = default);
    Task<ServiceResult<Transcript>> GetTranscriptAsync(int studentId, CancellationToken cancellationToken = default);

    /// <summary>Excel'e aktarma (5.8): listeyle aynı filtre ve sıra, sayfalama yok. Yalnızca danışman ve bölüm yetkilisi.</summary>
    Task<ServiceResult<IReadOnlyList<StudentExportRow>>> ExportAsync(StudentListQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Öğrenci listesi, detay (OBS bilgileri) ve transkript. Tüm erişimler IStudentAccessPolicy'den geçer.</summary>
public class StudentQueryService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    ICurrentUser currentUser,
    IAuditLogger audit,
    ITermCalendar termCalendar,
    ICurriculumProgressCalculator curriculumProgress,
    IScholarshipScoreCalculator scoreCalculator) : IStudentQueryService
{
    /// <summary>Türkçe harfler için (ı/I, i/İ eşleşmesi; Ç, Ş, Ü sıralaması) sorguda kullanılan karşılaştırma kuralı.</summary>
    internal const string TurkishCollation = "Turkish_CI_AS";
    private const int MaxPageSize = 100;

    public async Task<ServiceResult<PagedResult<StudentListItem>>> ListAsync(
        StudentListQuery query, CancellationToken cancellationToken = default)
    {
        // Uyarı bilgisi ("Dikkat", GANO riski) danışmana ve bölüm yetkilisine gösterilir (bölüm başkanı danışmanın gördüğünü görür)
        var includeAlerts = currentUser.IsInRole(Roles.Advisor) || currentUser.IsInRole(Roles.DepartmentAdmin);
        var filtered = await FilterAsync(query, includeAlerts, cancellationToken);
        if (filtered.Error is { } error)
        {
            return Fail<PagedResult<StudentListItem>>(error, filtered.Message!);
        }
        var students = filtered.Students!;
        var ordered = filtered.Ordered!;

        // Öğrenci kendi listesinde yalnızca kendisiyle paylaşılan görüşmeleri "son görüşme" olarak görür
        var sharedNotesOnly = currentUser.IsInRole(Roles.Student);
        var defaultGpaThreshold = AlertRules.Defaults.GpaThreshold;

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var totalCount = await students.CountAsync(cancellationToken);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new StudentListItem(
                s.Id,
                s.StudentNumber,
                s.FirstName,
                s.LastName,
                s.ClassYear,
                s.Status,
                s.IsActive,
                s.CanGraduate,
                s.Gpa,
                s.TotalEcts,
                s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName)
                    .FirstOrDefault(),
                db.MeetingNotes
                    .Where(n => n.StudentId == s.Id && (!sharedNotesOnly || n.IsSharedWithStudent))
                    .Max(n => (DateOnly?)n.MeetingDate),
                null,   // RequiresAttention: aşağıda tek noktadaki ifadeyle (StudentAttention) doldurulur
                includeAlerts
                    ? s.Gpa != null && s.Gpa < (db.DepartmentAlertSettings
                        .Where(d => d.DepartmentId == s.DepartmentId)
                        .Select(d => (decimal?)d.GpaThreshold)
                        .FirstOrDefault() ?? defaultGpaThreshold)
                    : null,
                0))
            .ToListAsync(cancellationToken);

        // Mezuniyet AKTS'si öğrencinin müfredatından (müfredat seçimi tek noktada: ICurriculumResolver)
        var graduationEcts = await curriculumProgress.GetGraduationEctsAsync(items.Select(i => i.Id).ToList(), cancellationToken);
        // "Dikkat" yalnızca danışmana ve bölüm yetkilisine; sayfadaki öğrenciler için panelle aynı tanımla (StudentAttention)
        HashSet<int>? attentionIds = null;
        if (includeAlerts && items.Count > 0)
        {
            var pageIds = items.Select(i => i.Id).ToList();
            attentionIds = (await db.Students.AsNoTracking()
                .Where(s => pageIds.Contains(s.Id))
                .Where(StudentAttention.RequiresAttention(db))
                .Select(s => s.Id)
                .ToListAsync(cancellationToken)).ToHashSet();
        }
        // Bilgi formu ve burs puanı (5.8): yalnızca danışman ve bölüm yetkilisi; puan tek noktada hesaplanır
        HashSet<int>? formIds = null;
        IReadOnlyDictionary<int, ScholarshipScore>? scores = null;
        if (includeAlerts && items.Count > 0)
        {
            var pageIds = items.Select(i => i.Id).ToList();
            formIds = (await db.StudentInfoForms.AsNoTracking()
                .Where(f => pageIds.Contains(f.StudentId)).Select(f => f.StudentId).ToListAsync(cancellationToken)).ToHashSet();
            scores = await scoreCalculator.CalculateAsync(pageIds, cancellationToken);
        }
        items = items.Select(i => i with
        {
            GraduationEcts = graduationEcts[i.Id],
            RequiresAttention = attentionIds?.Contains(i.Id),
            FormFilled = formIds?.Contains(i.Id),
            ScholarshipScore = scores?[i.Id].Total,
            NeedsMealScholarship = scores?[i.Id].NeedsMealScholarship
        }).ToList();

        return ServiceResult<PagedResult<StudentListItem>>.Ok(new PagedResult<StudentListItem>(items, totalCount, page, pageSize));
    }

    /// <summary>Filtrelemenin sonucu: sıralı sorgu ya da hata.</summary>
    private sealed record Filtered(IQueryable<Student>? Students, IOrderedQueryable<Student>? Ordered, ServiceError? Error, string? Message)
    {
        public static Filtered Fail(ServiceError error, string message) => new(null, null, error, message);
    }

    /// <summary>
    /// Liste ve Excel'in ortak filtresi (5.8): Excel'deki satırlar ekrandaki filtreli listeyle aynı olsun diye tek yerde.
    /// Önce veritabanında süzülür; burs puanına dayanan filtreler (puan saklanmadığı için) kalan öğrencilerde bellekte
    /// hesaplanıp uygulanır.
    /// </summary>
    private async Task<Filtered> FilterAsync(StudentListQuery query, bool includeAlerts, CancellationToken cancellationToken)
    {
        if (query.GpaMin > query.GpaMax)
        {
            return Filtered.Fail(ServiceError.Validation, "GANO alt sınırı üst sınırdan büyük olamaz.");
        }
        if (!string.IsNullOrWhiteSpace(query.Status) && !includeAlerts)
        {
            return Filtered.Fail(ServiceError.Forbidden, "Takip durumuna göre filtreleme yalnızca danışmanlar ve bölüm yetkilisi içindir.");
        }
        if (query.HasCounselingFilters && !includeAlerts)
        {
            return Filtered.Fail(ServiceError.Forbidden, "Bu filtreler yalnızca danışmanlar ve bölüm yetkilisi içindir.");
        }
        if (query.ObisStatus is { } obisStatusValue && !Enum.IsDefined(obisStatusValue))
        {
            return Filtered.Fail(ServiceError.Validation, "Geçersiz öğrenim durumu.");
        }
        if (query.BloodType is { } bloodTypeValue && !Enum.IsDefined(bloodTypeValue))
        {
            return Filtered.Fail(ServiceError.Validation, "Geçersiz kan grubu.");
        }
        if (query.BirthProvinceCode is { } b && !Provinces.IsValid(b) || query.FamilyProvinceCode is { } f && !Provinces.IsValid(f))
        {
            return Filtered.Fail(ServiceError.Validation, "İl plaka kodu 1 ile 81 arasında olmalıdır.");
        }
        if (query.ScoreMin is < 0 or > 100)
        {
            return Filtered.Fail(ServiceError.Validation, "Burs puanı 0 ile 100 arasında olmalıdır.");
        }
        var scholarshipFilter = query.Scholarship?.Trim().ToLowerInvariant();
        if (scholarshipFilter is not (null or "" or "any" or "none" or "kyk"))
        {
            return Filtered.Fail(ServiceError.Validation, $"Geçersiz burs filtresi: '{query.Scholarship}'. Kullanılabilir değerler: any, none, kyk.");
        }

        var students = accessPolicy.VisibleStudents().AsNoTracking();

        if (!query.IncludeInactive)
        {
            students = students.Where(s => s.IsActive);
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            students = students.Where(s =>
                s.StudentNumber.Contains(term) ||
                EF.Functions.Collate(s.FirstName + " " + s.LastName, TurkishCollation).Contains(term));
        }
        if (query.ClassYear is { } classYear)
        {
            students = students.Where(s => s.ClassYear == classYear);
        }
        // Öğrenim durumu ve "mezun olabilir" OBİS'ten gelen gerçek veriye dayanır (tahmin yok); birlikte kullanılabilir
        if (query.ObisStatus is { } obisStatus)
        {
            students = students.Where(s => s.Status == obisStatus);
        }
        if (query.CanGraduate is { } canGraduate)
        {
            students = students.Where(s => s.CanGraduate == canGraduate);
        }
        if (query.GpaMin is { } gpaMin)
        {
            students = students.Where(s => s.Gpa >= gpaMin);
        }
        if (query.GpaMax is { } gpaMax)
        {
            students = students.Where(s => s.Gpa <= gpaMax);
        }
        if (query.AdvisorId is { } advisorId)
        {
            students = students.Where(s => s.AdvisorAssignments.Any(a => a.AdvisorId == advisorId && a.EndDate == null));
        }

        // Bilgi formuna dayanan filtreler: formu olmayan öğrenci bu filtrelerin hiçbirine girmez (bilgisi yok)
        var forms = db.StudentInfoForms;
        if (query.FormFilled is { } formFilled)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id) == formFilled);
        }
        if (query.MartyrOrVeteranRelative is { } martyr)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.IsMartyrOrVeteranRelative == martyr));
        }
        if (query.BirthProvinceCode is { } birthProvince)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.BirthProvinceCode == birthProvince));
        }
        if (query.FamilyProvinceCode is { } familyProvince)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.FamilyProvinceCode == familyProvince));
        }
        if (query.ReportedDisability is { } reported)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.HasReportedDisability == reported));
        }
        if (query.UnreportedHealthIssue is { } unreported)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.HasUnreportedHealthIssue == unreported));
        }
        if (query.BloodType is { } bloodType)
        {
            students = students.Where(s => forms.Any(x => x.StudentId == s.Id && x.BloodType == bloodType));
        }

        // Burs satırları (5.5)
        var scholarships = db.StudentScholarships;
        switch (scholarshipFilter)
        {
            case "any":
                students = students.Where(s => scholarships.Any(x => x.StudentId == s.Id));
                break;
            case "none":
                students = students.Where(s => forms.Any(x => x.StudentId == s.Id) && !scholarships.Any(x => x.StudentId == s.Id));
                break;
            case "kyk":
                students = students.Where(s => scholarships.Any(x => x.StudentId == s.Id
                    && (x.Type == ScholarshipType.KykScholarship || x.Type == ScholarshipType.KykLoan)));
                break;
        }

        // "Dikkat": kapanmamış uyarı veya en son görüşme notunda takip işareti (tanım tek noktada: StudentAttention)
        switch (query.Status?.Trim().ToLowerInvariant())
        {
            case null or "":
                break;
            case "attention":
                students = students.Where(StudentAttention.RequiresAttention(db));
                break;
            case "normal":
                students = students.Where(StudentAttention.NotRequiresAttention(db));
                break;
            default:
                return Filtered.Fail(ServiceError.Validation,
                    $"Geçersiz durum: '{query.Status}'. Kullanılabilir değerler: attention, normal.");
        }

        // Burs puanı saklanmaz: kalan öğrencilerin puanı tek hesap noktasında hesaplanıp süzülür
        if (query.ScoreMin is not null || query.NeedsMealScholarship is not null)
        {
            var candidateIds = await students.Select(s => s.Id).ToListAsync(cancellationToken);
            var scores = await scoreCalculator.CalculateAsync(candidateIds, cancellationToken);
            var matching = scores.Values
                .Where(sc => sc.Total is { } total
                    && (query.ScoreMin is not { } min || total >= min)
                    && (query.NeedsMealScholarship is not { } need || sc.NeedsMealScholarship == need))
                .Select(sc => sc.StudentId)
                .ToList();
            students = students.Where(s => matching.Contains(s.Id));
        }

        IOrderedQueryable<Student>? ordered = query.Sort?.ToLowerInvariant() switch
        {
            null or "" or "name" => OrderByName(students),
            "number" => students.OrderBy(s => s.StudentNumber),
            "gpa" => students.OrderBy(s => s.Gpa).ThenBy(s => s.StudentNumber),
            "classyear" => students.OrderBy(s => s.ClassYear).ThenBy(s => s.StudentNumber),
            _ => null
        };
        if (ordered is null)
        {
            return Filtered.Fail(ServiceError.Validation,
                $"Geçersiz sıralama: '{query.Sort}'. Kullanılabilir değerler: name, number, gpa, classYear.");
        }
        return new Filtered(students, ordered, null, null);
    }

    public async Task<ServiceResult<IReadOnlyList<StudentExportRow>>> ExportAsync(
        StudentListQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<IReadOnlyList<StudentExportRow>>(ServiceError.Forbidden, "Excel'e aktarma yalnızca danışmanlar ve bölüm yetkilisi içindir.");
        }
        var filtered = await FilterAsync(query, includeAlerts: true, cancellationToken);
        if (filtered.Error is { } error)
        {
            return Fail<IReadOnlyList<StudentExportRow>>(error, filtered.Message!);
        }

        // Listeyle aynı sıra ve aynı öğrenciler; sayfalama yok
        var baseRows = await filtered.Ordered!
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.ClassYear, s.Status, s.CanGraduate, s.Gpa, s.TotalEcts,
                AdvisorName = s.AdvisorAssignments
                    .Where(a => a.EndDate == null)
                    .Select(a => a.Advisor.Title + " " + a.Advisor.FirstName + " " + a.Advisor.LastName)
                    .FirstOrDefault(),
                LastMeetingDate = db.MeetingNotes.Where(n => n.StudentId == s.Id).Max(n => (DateOnly?)n.MeetingDate)
            })
            .ToListAsync(cancellationToken);
        var ids = baseRows.Select(r => r.Id).ToList();
        var attentionIds = (await db.Students.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Where(StudentAttention.RequiresAttention(db))
            .Select(s => s.Id)
            .ToListAsync(cancellationToken)).ToHashSet();
        var forms = await db.StudentInfoForms.AsNoTracking()
            .Where(f => ids.Contains(f.StudentId))
            .Select(f => new
            {
                f.StudentId, f.BirthProvinceCode, f.FamilyProvinceCode, f.BloodType, f.IsMartyrOrVeteranRelative,
                f.HasReportedDisability, f.DisabilityPercentage, f.HasUnreportedHealthIssue
            })
            .ToDictionaryAsync(f => f.StudentId, cancellationToken);
        var scholarshipNames = (await db.StudentScholarships.AsNoTracking()
                .Where(x => ids.Contains(x.StudentId))
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.StudentId, x => ScholarshipRules.ToItem(x).Name);
        var scores = await scoreCalculator.CalculateAsync(ids, cancellationToken);

        var rows = baseRows.Select(r =>
        {
            var form = forms.GetValueOrDefault(r.Id);
            var score = scores[r.Id];
            return new StudentExportRow(
                r.StudentNumber, $"{r.FirstName} {r.LastName}", r.ClassYear, r.Status, r.CanGraduate, r.Gpa, r.TotalEcts,
                r.AdvisorName, attentionIds.Contains(r.Id), r.LastMeetingDate,
                form is not null,
                Provinces.NameOf(form?.BirthProvinceCode), Provinces.NameOf(form?.FamilyProvinceCode), form?.BloodType,
                form?.IsMartyrOrVeteranRelative, form?.HasReportedDisability,
                form is { HasReportedDisability: true } ? form.DisabilityPercentage : null,
                form?.HasUnreportedHealthIssue,
                string.Join("; ", scholarshipNames[r.Id]),
                score.Total, score.NeedsMealScholarship);
        }).ToList();

        // KVKK: dosya cihazdan çıkar; kimin hangi filtrelerle kaç satır aldığı kayda geçer
        await audit.LogAsync(AuditActions.StudentListExported, currentUser.UserId, nameof(Student), null,
            details: $"{rows.Count} satır; filtreler: {DescribeFilters(query)}", cancellationToken: cancellationToken);
        return ServiceResult<IReadOnlyList<StudentExportRow>>.Ok(rows);
    }

    /// <summary>Audit için seçili filtrelerin kısa özeti (değerler kişisel veri değildir: il kodu, kan grubu, eşik).</summary>
    private static string DescribeFilters(StudentListQuery q)
    {
        var parts = new List<string>();
        void Add(string name, object? value)
        {
            if (value is not null && value is not "") parts.Add($"{name}={value}");
        }
        Add("ara", string.IsNullOrWhiteSpace(q.Search) ? null : "(var)");
        Add("sinif", q.ClassYear);
        Add("ogrenimDurumu", q.ObisStatus);
        Add("mezunOlabilir", q.CanGraduate);
        Add("ganoMin", q.GpaMin);
        Add("ganoMax", q.GpaMax);
        Add("takip", q.Status);
        Add("danisman", q.AdvisorId);
        Add("form", q.FormFilled);
        Add("sehitGazi", q.MartyrOrVeteranRelative);
        Add("dogumIli", q.BirthProvinceCode);
        Add("aileIli", q.FamilyProvinceCode);
        Add("resmiEngel", q.ReportedDisability);
        Add("gayriresmiEngel", q.UnreportedHealthIssue);
        Add("kanGrubu", q.BloodType);
        Add("burs", q.Scholarship);
        Add("puanMin", q.ScoreMin);
        Add("yemekBursu", q.NeedsMealScholarship);
        return parts.Count == 0 ? "yok" : string.Join(", ", parts);
    }

    public async Task<ServiceResult<StudentDetail>> GetDetailAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var denied = await CheckAccessAsync<StudentDetail>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var student = await db.Students.AsNoTracking().Include(s => s.Department)
            .SingleAsync(s => s.Id == studentId, cancellationToken);

        var advisor = await db.AdvisorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndDate == null)
            .Select(a => new AdvisorSummary(a.Advisor.Id, a.Advisor.Title, a.Advisor.FirstName, a.Advisor.LastName, a.Advisor.Email))
            .SingleOrDefaultAsync(cancellationToken);

        var termResults = (await db.StudentTermResults.AsNoTracking()
                .Where(r => r.StudentId == studentId)
                .OrderBy(r => r.Term.StartDate)
                .Select(r => new { r.Term.AcademicYear, r.Term.Season, r.TermGpa, r.EctsEarned })
                .ToListAsync(cancellationToken))
            .Select(r => new TermResultItem(r.AcademicYear, r.Season, TermLabels.Format(r.AcademicYear, r.Season), r.TermGpa, r.EctsEarned))
            .ToList();

        var thresholds = await db.GetThresholdsAsync(student.DepartmentId, cancellationToken);
        var currentTerm = await termCalendar.GetCurrentTermAsync(cancellationToken);
        var currentCourses = currentTerm is null
            ? []
            : await db.StudentCourseEnrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId && e.TermId == currentTerm.Id)
                .OrderBy(e => e.Course.Code)
                .Select(e => new CurrentCourseItem(e.Course.Code, e.Course.Name, e.Course.Ects, e.AttemptNumber,
                    e.AttemptNumber > 1, e.AbsenceCount, e.AbsenceLimit, e.LetterGrade,
                    AlertRules.IsAbsenceNearLimit(e.AbsenceCount, e.AbsenceLimit, thresholds.AbsenceMarginWeeks)))
                .ToListAsync(cancellationToken);

        var lastSync = await db.SyncRuns.AsNoTracking()
            .Where(r => r.Succeeded)
            .OrderByDescending(r => r.FinishedAt)
            .Select(r => (DateTime?)r.FinishedAt)
            .FirstOrDefaultAsync(cancellationToken);

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            cancellationToken: cancellationToken);

        return ServiceResult<StudentDetail>.Ok(new StudentDetail(
            student.Id,
            student.StudentNumber,
            student.FirstName,
            student.LastName,
            student.Department.Name,
            student.Department.FacultyName,
            student.ClassYear,
            student.Status,
            student.IsActive,
            student.Email,
            student.EnrolledOn,
            student.EducationType,
            student.CanGraduate,
            student.HasDisciplinaryPenalty,
            student.ExceedsNormalDuration,
            student.Gpa,
            termResults.LastOrDefault()?.TermGpa,
            thresholds.GpaThreshold,
            student.TotalEcts,
            (await curriculumProgress.GetGraduationEctsAsync([studentId], cancellationToken))[studentId],
            currentCourses.Sum(c => c.Ects),
            currentTerm is null ? null : TermLabels.Format(currentTerm.AcademicYear, currentTerm.Season),
            termResults,
            currentCourses,
            advisor,
            lastSync));
    }

    public async Task<ServiceResult<Transcript>> GetTranscriptAsync(int studentId, CancellationToken cancellationToken = default)
    {
        var denied = await CheckAccessAsync<Transcript>(studentId, cancellationToken);
        if (denied is not null)
        {
            return denied;
        }

        var student = await db.Students.AsNoTracking().SingleAsync(s => s.Id == studentId, cancellationToken);
        var termGpas = await db.StudentTermResults.AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .ToDictionaryAsync(r => r.TermId, r => r.TermGpa, cancellationToken);

        var enrollments = await db.StudentCourseEnrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .Select(e => new
            {
                e.TermId, e.Term.AcademicYear, e.Term.Season, e.Term.StartDate,
                Course = new TranscriptCourse(e.Course.Code, e.Course.Name, e.Course.Credit, e.Course.Ects,
                    e.LetterGrade, e.Status, e.AttemptNumber)
            })
            .ToListAsync(cancellationToken);

        var terms = enrollments
            .GroupBy(e => new { e.TermId, e.AcademicYear, e.Season, e.StartDate })
            .OrderBy(g => g.Key.StartDate)
            .Select(g => new TranscriptTerm(
                g.Key.AcademicYear,
                g.Key.Season,
                TermLabels.Format(g.Key.AcademicYear, g.Key.Season),
                termGpas.TryGetValue(g.Key.TermId, out var gpa) ? gpa : null,
                g.Select(e => e.Course).OrderBy(c => c.Code).ToList()))
            .ToList();

        await audit.LogAsync(AuditActions.StudentViewed, currentUser.UserId, nameof(Student), studentId.ToString(),
            details: "Transkript", cancellationToken: cancellationToken);

        return ServiceResult<Transcript>.Ok(new Transcript(
            student.Id, student.StudentNumber, $"{student.FirstName} {student.LastName}", student.Gpa, terms));
    }

    private async Task<ServiceResult<T>?> CheckAccessAsync<T>(int studentId, CancellationToken cancellationToken) =>
        await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken) switch
        {
            StudentAccessResult.NotFound => Fail<T>(ServiceError.NotFound, "Öğrenci bulunamadı."),
            StudentAccessResult.Forbidden => Fail<T>(ServiceError.Forbidden, "Bu öğrencinin bilgilerini görme yetkiniz yok."),
            _ => null
        };

    private static IOrderedQueryable<Student> OrderByName(IQueryable<Student> students) =>
        students
            .OrderBy(s => EF.Functions.Collate(s.LastName, TurkishCollation))
            .ThenBy(s => EF.Functions.Collate(s.FirstName, TurkishCollation))
            .ThenBy(s => s.StudentNumber);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
