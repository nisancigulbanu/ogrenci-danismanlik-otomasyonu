using Microsoft.EntityFrameworkCore;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;
using OgrenciDanismanlik.Domain.Entities;

namespace OgrenciDanismanlik.Application.Emails;

public interface IEmailTemplateService
{
    /// <summary>Hazır şablonlar ve danışmanın kendi şablonları (ada göre).</summary>
    Task<ServiceResult<IReadOnlyList<EmailTemplateItem>>> ListAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<EmailTemplateItem>> CreateAsync(EmailTemplateRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<EmailTemplateItem>> UpdateAsync(int id, EmailTemplateRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Mail şablonları (8.7). Hazır şablonlar koddadır ve değiştirilemez; danışman kendi şablonlarını ekler, düzenler, siler.
/// Başka danışmanın şablonu 403. Yalnızca danışman.
/// </summary>
public class EmailTemplateService(IApplicationDbContext db, ICurrentUser currentUser, IAppClock clock) : IEmailTemplateService
{
    public async Task<ServiceResult<IReadOnlyList<EmailTemplateItem>>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<IReadOnlyList<EmailTemplateItem>>();
        }
        var own = await db.EmailTemplates.AsNoTracking()
            .Where(t => t.AdvisorId == advisorId)
            .ToListAsync(cancellationToken);
        var items = BuiltInEmailTemplates.All
            .Select(t => new EmailTemplateItem(t.Key, null, t.Name, t.Subject, t.Body, BuiltIn: true, UpdatedAt: null))
            .Concat(own.OrderBy(t => t.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true)).Select(ToItem))
            .ToList();
        return ServiceResult<IReadOnlyList<EmailTemplateItem>>.Ok(items);
    }

    public async Task<ServiceResult<EmailTemplateItem>> CreateAsync(EmailTemplateRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<EmailTemplateItem>();
        }
        if (Validate(request) is { } error)
        {
            return Fail<EmailTemplateItem>(ServiceError.Validation, error);
        }
        if (await db.EmailTemplates.CountAsync(t => t.AdvisorId == advisorId, cancellationToken) >= EmailRules.MaxTemplatesPerAdvisor)
        {
            return Fail<EmailTemplateItem>(ServiceError.Validation,
                $"En fazla {EmailRules.MaxTemplatesPerAdvisor} şablonunuz olabilir; kullanmadıklarınızı silin.");
        }
        var now = clock.UtcNow;
        var template = new EmailTemplate
        {
            AdvisorId = advisorId,
            Name = request.Name.Trim(),
            Subject = request.Subject.Trim(),
            Body = EmailRules.NormalizeBody(request.Body),
            CreatedAt = now,
            UpdatedAt = now
        };
        db.EmailTemplates.Add(template);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<EmailTemplateItem>.Ok(ToItem(template));
    }

    public async Task<ServiceResult<EmailTemplateItem>> UpdateAsync(
        int id, EmailTemplateRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<EmailTemplateItem>();
        }
        var (template, failure) = await OwnedAsync<EmailTemplateItem>(id, advisorId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        if (Validate(request) is { } error)
        {
            return Fail<EmailTemplateItem>(ServiceError.Validation, error);
        }
        template!.Name = request.Name.Trim();
        template.Subject = request.Subject.Trim();
        template.Body = EmailRules.NormalizeBody(request.Body);
        template.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<EmailTemplateItem>.Ok(ToItem(template));
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!IsAdvisor(out var advisorId))
        {
            return Forbidden<bool>();
        }
        var (template, failure) = await OwnedAsync<bool>(id, advisorId, cancellationToken);
        if (failure is not null)
        {
            return failure;
        }
        db.EmailTemplates.Remove(template!);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult<bool>.Ok(true);
    }

    private static string? Validate(EmailTemplateRequest request) =>
        EmailRules.ValidateTemplateName(request.Name) ?? EmailRules.Validate(request.Subject, request.Body);

    private async Task<(EmailTemplate? Template, ServiceResult<T>? Failure)> OwnedAsync<T>(
        int id, int advisorId, CancellationToken cancellationToken)
    {
        var template = await db.EmailTemplates.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (template is null)
        {
            return (null, Fail<T>(ServiceError.NotFound, "Şablon bulunamadı."));
        }
        return template.AdvisorId == advisorId
            ? (template, null)
            : (null, Fail<T>(ServiceError.Forbidden, "Bu şablon başka bir danışmana ait."));
    }

    private static EmailTemplateItem ToItem(EmailTemplate t) =>
        new(t.Id.ToString(), t.Id, t.Name, t.Subject, t.Body, BuiltIn: false, t.UpdatedAt);

    private bool IsAdvisor(out int advisorId)
    {
        advisorId = currentUser.AdvisorId ?? 0;
        return currentUser.IsInRole(Roles.Advisor) && currentUser.AdvisorId is not null;
    }

    private static ServiceResult<T> Forbidden<T>() => Fail<T>(ServiceError.Forbidden, "Mail şablonlarını yalnızca danışmanlar kullanabilir.");

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
