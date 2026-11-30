using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using OgrenciDanismanlik.Application.Auditing;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain.Common;
using OgrenciDanismanlik.Domain.Entities;
using OgrenciDanismanlik.Infrastructure.Persistence;

namespace OgrenciDanismanlik.Infrastructure.Auditing;

/// <summary>
/// IAuditedEntity olarak işaretli kayıtlardaki kullanıcı değişikliklerini, aynı kayıt işleminde AuditLogs'a yazar.
/// Kullanıcısı olmayan işlemler (arka plan) ve SuppressEntityAudit açıkken (senkronizasyon) loglama yapılmaz.
/// </summary>
public class AuditSaveChangesInterceptor(ICurrentUser currentUser, IHttpContextAccessor httpContextAccessor, TimeProvider time)
    : SaveChangesInterceptor
{
    // Yeni eklenen kayıtların Id'si kaydetmeden önce bilinmez; kayıttan sonra doldurmak için tutulur
    private readonly List<(EntityEntry Entry, AuditLog Log)> _pendingIds = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        CollectAuditLogs(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        CollectAuditLogs(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null && FillGeneratedIds())
        {
            await eventData.Context.SaveChangesAsync(cancellationToken);
        }
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not null && FillGeneratedIds())
        {
            eventData.Context.SaveChanges();
        }
        return base.SavedChanges(eventData, result);
    }

    private void CollectAuditLogs(DbContext? context)
    {
        if (context is null || currentUser.UserId is null || context is AppDbContext { SuppressEntityAudit: true })
        {
            return;
        }

        var entries = context.ChangeTracker.Entries<IAuditedEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in entries)
        {
            var log = new AuditLog
            {
                OccurredAt = time.GetUtcNow().UtcDateTime,
                UserId = currentUser.UserId,
                Action = entry.State switch
                {
                    EntityState.Added => AuditActions.Created,
                    EntityState.Modified => AuditActions.Updated,
                    _ => AuditActions.Deleted
                },
                EntityType = entry.Metadata.ClrType.Name,
                EntityId = PrimaryKey(entry),
                IpAddress = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
                Details = Describe(entry)
            };
            context.Add(log);

            if (entry.State == EntityState.Added)
            {
                _pendingIds.Add((entry, log));
            }
        }
    }

    private bool FillGeneratedIds()
    {
        if (_pendingIds.Count == 0)
        {
            return false;
        }
        foreach (var (entry, log) in _pendingIds)
        {
            log.EntityId = PrimaryKey(entry);
        }
        _pendingIds.Clear();
        return true;
    }

    private static string? PrimaryKey(EntityEntry entry) =>
        entry.Metadata.FindPrimaryKey()?.Properties
            .Select(p => entry.Property(p.Name).CurrentValue?.ToString())
            .FirstOrDefault();

    /// <summary>Log detayında enum'lar API'deki gibi metin olarak yazılır ("Online", 1 değil).</summary>
    private static readonly JsonSerializerOptions DetailsJson = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Maskeli alanların değeri yerine yazılan metin.</summary>
    public const string MaskedValue = "(gizli)";

    /// <summary>
    /// Eklemede tüm alanlar, güncellemede yalnızca değişen alanlar (eski → yeni), silmede kaydın bağlı olduğu
    /// kayıtlar (yabancı anahtarlar, ör. StudentId) JSON olarak yazılır.
    /// [AuditMasked] alanların değeri hiçbir zaman yazılmaz: eklemede "(gizli)", güncellemede yalnızca { Changed: true }.
    /// </summary>
    private static string? Describe(EntityEntry entry)
    {
        // Eşzamanlılık damgası (RowVersion) teknik bir alandır; log'a yazılmaz
        var properties = entry.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsConcurrencyToken);
        object? details = entry.State switch
        {
            EntityState.Added => properties.ToDictionary<PropertyEntry, string, object?>(
                p => p.Metadata.Name,
                p => IsMasked(p) ? (p.CurrentValue is null ? null : MaskedValue) : p.CurrentValue),
            EntityState.Modified => properties.Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue)).ToDictionary<PropertyEntry, string, object?>(
                p => p.Metadata.Name,
                p => IsMasked(p) ? new { Changed = true } : new { Old = p.OriginalValue, New = p.CurrentValue }),
            EntityState.Deleted => properties.Where(p => p.Metadata.IsForeignKey())
                .ToDictionary<PropertyEntry, string, object?>(p => p.Metadata.Name, p => p.OriginalValue),
            _ => null
        };
        return details is null ? null : JsonSerializer.Serialize(details, DetailsJson);
    }

    private static bool IsMasked(PropertyEntry property) =>
        property.Metadata.PropertyInfo?.IsDefined(typeof(AuditMaskedAttribute), inherit: true) == true
        // Sınıf düzeyinde maske: yabancı anahtarlar (ör. StudentId) hangi kaydın değiştiğini göstermek için açık kalır
        || (property.EntityEntry.Metadata.ClrType.IsDefined(typeof(AuditMaskedAttribute), inherit: true)
            && !property.Metadata.IsForeignKey());
}
