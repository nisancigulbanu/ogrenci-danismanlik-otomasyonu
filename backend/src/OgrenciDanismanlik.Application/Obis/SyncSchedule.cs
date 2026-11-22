namespace OgrenciDanismanlik.Application.Obis;

/// <summary>Gece senkronizasyonunun zaman kuralı (saf, birim testli).</summary>
public static class SyncSchedule
{
    /// <summary>
    /// Bir sonraki çalışma (UTC): uygulamanın saat dilimindeki "bugün saat <paramref name="time"/>" henüz gelmediyse o an,
    /// geldiyse ya da tam o andaysa yarın aynı saat. Saat dilimi dönüşümü yaz saati geçişlerini de doğru hesaplar.
    /// </summary>
    public static DateTime NextRunUtc(DateTime utcNow, TimeOnly time, TimeZoneInfo timeZone)
    {
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), timeZone);
        var candidate = DateOnly.FromDateTime(localNow).ToDateTime(time);
        if (candidate <= localNow)
        {
            candidate = candidate.AddDays(1);
        }
        // Geçersiz yerel saat (ileri saat geçişinde atlanan saat) bir saat sonraya kayar
        if (timeZone.IsInvalidTime(candidate))
        {
            candidate = candidate.AddHours(1);
        }
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(candidate, DateTimeKind.Unspecified), timeZone);
    }
}
