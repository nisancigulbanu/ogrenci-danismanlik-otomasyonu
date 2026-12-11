using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.InfoForms;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Domain.Enums;

namespace OgrenciDanismanlik.Application.Emails;

public interface IEmailService
{
    EmailStatusInfo Status();

    /// <summary>Alıcılar ve gidecekleri adresler (8.8; konu ve metin gerekmez); filtre yalnızca StudentIds verilmediğinde kullanılır.</summary>
    Task<ServiceResult<EmailRecipientList>> RecipientsAsync(EmailRecipientsRequest request, StudentListQuery filter,
        CancellationToken cancellationToken = default);

    /// <summary>Gönderim öncesi özet; filtre yalnızca StudentIds verilmediğinde kullanılır.</summary>
    Task<ServiceResult<EmailPreview>> PreviewAsync(EmailComposeRequest request, StudentListQuery filter, CancellationToken cancellationToken = default);

    /// <summary>Maili her alıcı için kuyruğa yazar (arka plan görevi gönderir) ve işlem kaydına yazar.</summary>
    Task<ServiceResult<EmailBatchItem>> SendAsync(EmailComposeRequest request, StudentListQuery filter, CancellationToken cancellationToken = default);

    /// <summary>Danışmanın gönderimleri (otomatik hatırlatmalar dahil), en yeni önce.</summary>
    Task<ServiceResult<PagedResult<EmailBatchItem>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<ServiceResult<EmailBatchDetail>> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Öğrenciye giden ve öğrencinin danışmana yazdığı mailler (öğrenci detayı; aktif danışman ve bölüm başkanı).</summary>
    Task<ServiceResult<PagedResult<StudentEmailItem>>> ListForStudentAsync(int studentId, int page, int pageSize,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Danışmanın öğrencilerine mail göndermesi (8.7). Yetki kuralları:
/// - Yalnızca danışman gönderir ve yalnızca AKTİF öğrencilerine (IStudentAccessPolicy). Bölüm başkanı göndermez
///   (yazabildiği tek yer bölüm ayarları), öğrenci detayında gönderilenleri salt okunur görür.
/// - Kişisel adres yalnızca GÖNDERİLMİŞ bilgi formundan alınır (taslak kullanılmaz); yoksa okul adresine gider.
/// - Elle adres (8.8) yalnızca tek öğrenciye yazarken girilir; işlem kaydına adres değil, elle girildiği yazılır.
/// - Her alıcıya ayrı mail (adresler birbirine görünmez); gönderim kuyruktan arka planda yapılır.
/// - İşlem kaydına sayı, adres seçimi ve alıcı seçimi yazılır; konu ve metin yazılmaz.
/// </summary>
public class EmailService(
    IApplicationDbContext db,
    IStudentAccessPolicy accessPolicy,
    IStudentQueryService students,
    ICurrentUser currentUser,
    IAuditLogger audit,
    IAppClock clock,
    IOptions<EmailOptions> options) : IEmailService
{
    private const int MaxPageSize = 100;

    public EmailStatusInfo Status() => new(options.Value.Enabled, EmailRules.MaxRecipients,
        EmailRules.SubjectMaxLength, EmailRules.BodyMaxLength,
        EmailRules.Placeholders.Select(p => new EmailPlaceholder(p.Key, p.Label)).ToList());

    public async Task<ServiceResult<EmailRecipientList>> RecipientsAsync(
        EmailRecipientsRequest request, StudentListQuery filter, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareRecipientsAsync(request.StudentIds, request.AddressChoice, request.ManualAddress, filter, cancellationToken);
        if (prepared.Failure is not null)
        {
            return ServiceResult<EmailRecipientList>.Fail(prepared.Failure.Value.Error, prepared.Failure.Value.Message);
        }
        var recipients = prepared.Recipients!;
        var items = recipients.Select(r => new EmailRecipientItem(r.Id, r.StudentNumber, r.FirstName, r.LastName,
            AddressesOf(r, request.AddressChoice, request.ManualAddress)
                .Select(a => new EmailRecipientAddress(a.Address, a.Source)).ToList())).ToList();
        return ServiceResult<EmailRecipientList>.Ok(new EmailRecipientList(
            items.Count, items.Sum(i => i.Addresses.Count), MissingPersonal(recipients, request.AddressChoice, request.ManualAddress), items));
    }

    public async Task<ServiceResult<EmailPreview>> PreviewAsync(
        EmailComposeRequest request, StudentListQuery filter, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(request, filter, cancellationToken);
        if (prepared.Failure is not null)
        {
            return ServiceResult<EmailPreview>.Fail(prepared.Failure.Value.Error, prepared.Failure.Value.Message);
        }
        var (advisor, recipients) = (prepared.Advisor!, prepared.Recipients!);
        var first = recipients[0];
        var fields = Fields(first, advisor);
        var manual = request.ManualAddress;
        return ServiceResult<EmailPreview>.Ok(new EmailPreview(
            recipients.Count,
            recipients.Sum(r => AddressesOf(r, request.AddressChoice, manual).Count),
            MissingPersonal(recipients, request.AddressChoice, manual),
            $"{first.FirstName} {first.LastName}",
            EmailRules.Render(request.Subject.Trim(), fields),
            EmailRules.Render(EmailRules.NormalizeBody(request.Body), fields) + EmailRules.ManualFooter(advisor.Name, advisor.Email)));
    }

    public async Task<ServiceResult<EmailBatchItem>> SendAsync(
        EmailComposeRequest request, StudentListQuery filter, CancellationToken cancellationToken = default)
    {
        if (!options.Value.Enabled)
        {
            return Fail<EmailBatchItem>(ServiceError.Conflict,
                "Mail gönderimi şu anda kapalı; sistem yöneticisinin mail sunucusu ayarlarını yapması gerekiyor.");
        }
        var prepared = await PrepareAsync(request, filter, cancellationToken);
        if (prepared.Failure is not null)
        {
            return Fail<EmailBatchItem>(prepared.Failure.Value.Error, prepared.Failure.Value.Message);
        }
        var (advisor, recipients) = (prepared.Advisor!, prepared.Recipients!);

        var now = clock.UtcNow;
        var subject = request.Subject.Trim();
        var body = EmailRules.NormalizeBody(request.Body);
        var batch = new EmailBatch
        {
            Kind = EmailKind.Manual,
            AdvisorId = advisor.Id,
            TemplateKey = string.IsNullOrWhiteSpace(request.TemplateKey) ? null : request.TemplateKey.Trim()[..Math.Min(request.TemplateKey.Trim().Length, 50)],
            Subject = subject,
            Body = body,
            AddressChoice = request.AddressChoice,
            CreatedAt = now
        };
        var footer = EmailRules.ManualFooter(advisor.Name, advisor.Email);
        foreach (var r in recipients)
        {
            var fields = Fields(r, advisor);
            foreach (var (address, source) in AddressesOf(r, request.AddressChoice, request.ManualAddress))
            {
                batch.Messages.Add(new EmailMessage
                {
                    StudentId = r.Id,
                    ToAddress = address,
                    AddressSource = source,
                    Subject = EmailRules.Render(subject, fields),
                    Body = EmailRules.Render(body, fields) + footer,
                    Status = EmailStatus.Pending,
                    NextAttemptAt = now
                });
            }
        }
        db.EmailBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);

        // KVKK: kimin kaç kişiye hangi adrese mail gönderdiği kayda geçer; konu ve metin yazılmaz
        var selection = request.StudentIds is null
            ? $"filtre ({StudentQueryService.DescribeFilters(filter)})"
            : "seçilen öğrenciler";
        // Elle girilen adresin kendisi yazılmaz (kişisel veri); yalnızca kullanıldığı
        var addressNote = batch.Messages.Any(m => m.AddressSource == EmailAddressSource.Manual)
            ? "elle girilen adres"
            : request.AddressChoice.ToString();
        await audit.LogAsync(AuditActions.EmailSent, currentUser.UserId, nameof(EmailBatch), batch.Id.ToString(),
            details: $"{recipients.Count} öğrenci, {batch.Messages.Count} mail; adres={addressNote}; "
                + $"şablon={batch.TemplateKey ?? "yok"}; alıcılar={selection}",
            cancellationToken: cancellationToken);

        return ServiceResult<EmailBatchItem>.Ok(await ItemsQuery(db.EmailBatches.Where(b => b.Id == batch.Id)).SingleAsync(cancellationToken));
    }

    public async Task<ServiceResult<PagedResult<EmailBatchItem>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<PagedResult<EmailBatchItem>>();
        }
        (page, pageSize) = (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));
        // Öğrencinin danışmana yazdığı mailler (8.8) danışmanın gönderimi değildir; öğrenci detayında görünür
        var own = db.EmailBatches.Where(b => b.AdvisorId == advisorId && b.Kind != EmailKind.StudentToAdvisor);
        var total = await own.CountAsync(cancellationToken);
        var pageQuery = own
            .OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id)
            .Skip((page - 1) * pageSize).Take(pageSize);
        var items = await ItemsQuery(pageQuery).ToListAsync(cancellationToken);
        return ServiceResult<PagedResult<EmailBatchItem>>.Ok(new PagedResult<EmailBatchItem>(items, total, page, pageSize));
    }

    public async Task<ServiceResult<EmailBatchDetail>> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<EmailBatchDetail>();
        }
        var batch = await db.EmailBatches.AsNoTracking().Where(b => b.Id == id && b.Kind != EmailKind.StudentToAdvisor)
            .Select(b => new { b.AdvisorId, b.Body }).SingleOrDefaultAsync(cancellationToken);
        if (batch is null)
        {
            return Fail<EmailBatchDetail>(ServiceError.NotFound, "Gönderim bulunamadı.");
        }
        if (batch.AdvisorId != advisorId)
        {
            return Fail<EmailBatchDetail>(ServiceError.Forbidden, "Bu gönderim başka bir danışmana ait.");
        }
        var item = await ItemsQuery(db.EmailBatches.Where(b => b.Id == id)).SingleAsync(cancellationToken);
        var messages = await db.EmailMessages.AsNoTracking()
            .Where(m => m.EmailBatchId == id)
            // Gönderilemeyenler önce (danışmanın ilgilenmesi gereken), sonra numara
            .OrderBy(m => m.Status == EmailStatus.Failed ? 0 : m.Status == EmailStatus.Pending ? 1 : 2)
            .ThenBy(m => m.Student.StudentNumber).ThenBy(m => m.Id)
            .Select(m => new EmailMessageItem(m.Id, m.StudentId, m.Student.StudentNumber, m.Student.FirstName, m.Student.LastName,
                m.ToAddress, m.AddressSource, m.Status, m.Attempts, m.SentAt))
            .ToListAsync(cancellationToken);
        return ServiceResult<EmailBatchDetail>.Ok(new EmailBatchDetail(item, batch.Body, messages));
    }

    public async Task<ServiceResult<PagedResult<StudentEmailItem>>> ListForStudentAsync(
        int studentId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsInRole(Roles.Advisor) && !currentUser.IsInRole(Roles.DepartmentAdmin))
        {
            return Fail<PagedResult<StudentEmailItem>>(ServiceError.Forbidden, "Gönderilen mailleri yalnızca danışman ve bölüm başkanı görür.");
        }
        switch (await accessPolicy.CheckDetailAccessAsync(studentId, cancellationToken))
        {
            case StudentAccessResult.NotFound:
                return Fail<PagedResult<StudentEmailItem>>(ServiceError.NotFound, "Öğrenci bulunamadı.");
            case StudentAccessResult.Forbidden:
                return Fail<PagedResult<StudentEmailItem>>(ServiceError.Forbidden, "Bu öğrencinin maillerine erişim yetkiniz yok.");
        }
        (page, pageSize) = (Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize));
        var query = db.EmailMessages.AsNoTracking().Where(m => m.StudentId == studentId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(m => m.Batch.CreatedAt).ThenByDescending(m => m.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(m => new StudentEmailItem(m.Id, m.Batch.Kind, m.Subject, m.Body, m.ToAddress, m.AddressSource, m.Status,
                m.Batch.CreatedAt, m.SentAt, m.Batch.Advisor.Title + " " + m.Batch.Advisor.FirstName + " " + m.Batch.Advisor.LastName))
            .ToListAsync(cancellationToken);
        return ServiceResult<PagedResult<StudentEmailItem>>.Ok(new PagedResult<StudentEmailItem>(items, total, page, pageSize));
    }

    // --- Yardımcılar ---

    private sealed record Recipient(int Id, string StudentNumber, string FirstName, string LastName, string SchoolEmail,
        string? PersonalEmail, string DepartmentName, int FormFilledPercent);

    private sealed record Sender(int Id, string Name, string Email);

    private sealed record Prepared(Sender? Advisor, IReadOnlyList<Recipient>? Recipients, (ServiceError Error, string Message)? Failure);

    /// <summary>Yetki, doğrulama ve alıcıların yüklenmesi (önizleme ve gönderim için ortak).</summary>
    private async Task<Prepared> PrepareAsync(EmailComposeRequest request, StudentListQuery filter, CancellationToken cancellationToken)
    {
        if (!IsAdvisor(out _))
        {
            return new Prepared(null, null, (ServiceError.Forbidden, "Mail yalnızca danışmanlar tarafından gönderilebilir."));
        }
        if (EmailRules.Validate(request.Subject, request.Body) is { } error)
        {
            return new Prepared(null, null, (ServiceError.Validation, error));
        }
        return await PrepareRecipientsAsync(request.StudentIds, request.AddressChoice, request.ManualAddress, filter, cancellationToken);
    }

    /// <summary>Alıcıların seçimi ve yüklenmesi: yetki, adres seçimi, elle adres kuralı, sınır, yalnızca aktif öğrenciler.</summary>
    private async Task<Prepared> PrepareRecipientsAsync(IReadOnlyList<int>? studentIds, EmailAddressChoice addressChoice,
        string? manualAddress, StudentListQuery filter, CancellationToken cancellationToken)
    {
        static Prepared Failed(ServiceError error, string message) => new(null, null, (error, message));

        if (!IsAdvisor(out var advisorId))
        {
            return Failed(ServiceError.Forbidden, "Mail yalnızca danışmanlar tarafından gönderilebilir.");
        }
        if (!Enum.IsDefined(addressChoice))
        {
            return Failed(ServiceError.Validation, "Mailin gideceği adresi seçin.");
        }
        if (manualAddress is not null)
        {
            // Yanlış kişiye toplu mail gitmesin diye elle adres yalnızca tek öğrenciye yazarken
            if (studentIds is not { Count: 1 })
            {
                return Failed(ServiceError.Validation, "Mail adresi yalnızca tek öğrenciye yazarken elle girilebilir.");
            }
            if (EmailRules.ValidateAddress(manualAddress) is { } addressError)
            {
                return Failed(ServiceError.Validation, addressError);
            }
        }

        IReadOnlyList<int> ids;
        if (studentIds is { } explicitIds)
        {
            ids = explicitIds.Distinct().ToList();
            if (ids.Count == 0)
            {
                return Failed(ServiceError.Validation, "Mailin gideceği en az bir öğrenci seçin.");
            }
        }
        else
        {
            var selected = await students.SelectStudentIdsAsync(filter, cancellationToken);
            if (!selected.Succeeded)
            {
                return Failed(selected.Error!.Value, selected.Message!);
            }
            ids = selected.Value!;
            if (ids.Count == 0)
            {
                return Failed(ServiceError.Validation, "Filtrelere uyan öğrenci yok.");
            }
        }
        if (ids.Count > EmailRules.MaxRecipients)
        {
            return Failed(ServiceError.Validation,
                $"Bir gönderimde en fazla {EmailRules.MaxRecipients} öğrenciye mail gönderilebilir ({ids.Count} öğrenci seçildi); filtreyi daraltın.");
        }

        var rawRecipients = await accessPolicy.VisibleStudents().AsNoTracking()
            .Where(s => ids.Contains(s.Id) && s.IsActive)
            .OrderBy(s => s.StudentNumber)
            .Select(s => new
            {
                s.Id, s.StudentNumber, s.FirstName, s.LastName, s.Email,
                PersonalEmail = db.StudentInfoForms.Where(f => f.StudentId == s.Id && f.SubmittedAt != null).Select(f => f.PersonalEmail).FirstOrDefault(),
                DepartmentName = s.Department.Name
            })
            .ToListAsync(cancellationToken);
        if (rawRecipients.Count != ids.Count)
        {
            return Failed(ServiceError.Forbidden, "Mail yalnızca aktif danışmanı olduğunuz öğrencilere gönderilebilir.");
        }
        var forms = await db.StudentInfoForms.AsNoTracking()
            .Where(f => ids.Contains(f.StudentId))
            .ToDictionaryAsync(f => f.StudentId, cancellationToken);
        var scholarshipCounts = await db.StudentScholarships.AsNoTracking()
            .Where(s => ids.Contains(s.StudentId))
            .GroupBy(s => s.StudentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        // Filtre sırası korunur (listede görülen sıra); önizlemedeki "ilk öğrenci" listedeki ilk öğrencidir
        var order = ids.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var recipients = rawRecipients
            .OrderBy(r => order[r.Id])
            .Select(r =>
            {
                var form = forms.GetValueOrDefault(r.Id);
                var percent = InfoFormCompletion.Compute(form, scholarshipCounts.GetValueOrDefault(r.Id)).Percent;
                return new Recipient(r.Id, r.StudentNumber, r.FirstName, r.LastName, r.Email, r.PersonalEmail, r.DepartmentName, percent);
            })
            .ToList();

        var advisor = await db.Advisors.AsNoTracking().Where(a => a.Id == advisorId)
            .Select(a => new Sender(a.Id, a.Title + " " + a.FirstName + " " + a.LastName, a.Email))
            .SingleAsync(cancellationToken);
        return new Prepared(advisor, recipients, null);
    }

    /// <summary>Öğrencinin adres(ler)i: elle adres verildiyse yalnızca o (kayıtlı adreslerden biriyse o kaynakla), yoksa seçime göre.</summary>
    private static IReadOnlyList<(string Address, EmailAddressSource Source)> AddressesOf(
        Recipient r, EmailAddressChoice choice, string? manualAddress) =>
        manualAddress is null
            ? EmailRules.Addresses(r.SchoolEmail, r.PersonalEmail, choice)
            : [EmailRules.ManualAddress(manualAddress, r.SchoolEmail, r.PersonalEmail)];

    /// <summary>Kişisel adres istendiği halde formunda kişisel adresi olmayan (okul adresine düşen) öğrenci sayısı.</summary>
    private static int MissingPersonal(IReadOnlyList<Recipient> recipients, EmailAddressChoice choice, string? manualAddress) =>
        manualAddress is not null || choice == EmailAddressChoice.School
            ? 0
            : recipients.Count(r => string.IsNullOrWhiteSpace(r.PersonalEmail));

    private static EmailFields Fields(Recipient r, Sender advisor) =>
        new(r.FirstName, r.LastName, r.StudentNumber, advisor.Name, r.DepartmentName, r.FormFilledPercent, Math.Max(0, 100 - r.FormFilledPercent));

    /// <summary>Satır projeksiyonu; süzme ve sıralama projeksiyondan ÖNCE yapılmalı (kayıt kurucusu SQL'e çevrilemez).</summary>
    private static IQueryable<EmailBatchItem> ItemsQuery(IQueryable<EmailBatch> source) =>
        source.AsNoTracking().Select(b => new EmailBatchItem(
            b.Id, b.Kind, b.Subject, b.AddressChoice,
            b.DocumentCategory != null ? b.DocumentCategory.Name : null,
            b.CreatedAt,
            b.Messages.Select(m => m.StudentId).Distinct().Count(),
            b.Messages.Count,
            b.Messages.Count(m => m.Status == EmailStatus.Sent),
            b.Messages.Count(m => m.Status == EmailStatus.Pending),
            b.Messages.Count(m => m.Status == EmailStatus.Failed)));

    private bool IsAdvisor(out int advisorId)
    {
        advisorId = currentUser.AdvisorId ?? 0;
        return currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is not null;
    }

    private static ServiceResult<T> Forbidden<T>() => Fail<T>(ServiceError.Forbidden, "Mailleri yalnızca danışmanlar görür.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
