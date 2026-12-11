namespace OgrenciDanismanlik.Application.MeetingNotes;

/// <summary>
/// Görüşme notu iş kuralları. Veritabanına ve saate bağımlı değildir (bugünün tarihi ve şimdiki zaman parametre
/// olarak verilir), bu yüzden birim testiyle doğrudan sınanabilir.
/// </summary>
public static class MeetingNoteRules
{
    public const int TopicTitleMaxLength = 100;
    public const int SummaryMaxLength = 4000;
    public const int DecisionMaxLength = 2000;
    public const int NextStepMaxLength = 1000;
    public const int FollowUpReasonMaxLength = 300;

    /// <summary>Danışman kendi notunu yalnızca oluşturduktan sonraki bu süre içinde silebilir; sonrasında yalnızca düzenler.</summary>
    public static readonly TimeSpan DeleteWindow = TimeSpan.FromHours(24);

    /// <summary>Geriye dönük en fazla bu kadar eski bir görüşme kaydedilebilir (yanlış yıl girişini yakalamak için).</summary>
    public const int MaxPastYears = 1;

    /// <summary>
    /// İsteği doğrular; geçerliyse null, değilse kullanıcıya gösterilecek Türkçe mesaj döner.
    /// Düzenlemede görüşme tarihi değişmediyse tarih aralığı kontrol edilmez (bir yıldan eski notlar da düzenlenebilsin).
    /// </summary>
    public static string? Validate(MeetingNoteRequest request, DateOnly today, DateOnly? originalMeetingDate = null)
    {
        if (!Enum.IsDefined(request.MeetingType))
        {
            return "Geçersiz görüşme türü.";
        }
        if (!Enum.IsDefined(request.Topic))
        {
            return "Geçersiz görüşme konusu.";
        }
        if (ValidateTopicTitle(request.Topic, request.TopicTitle) is { } topicError)
        {
            return topicError;
        }

        var summary = request.Summary?.Trim() ?? "";
        if (summary.Length == 0)
        {
            return "Görüşme özeti boş olamaz.";
        }
        if (summary.Length > SummaryMaxLength)
        {
            return $"Görüşme özeti en fazla {SummaryMaxLength} karakter olabilir.";
        }
        if ((request.Decision?.Trim().Length ?? 0) > DecisionMaxLength)
        {
            return $"Alınan karar en fazla {DecisionMaxLength} karakter olabilir.";
        }
        if ((request.NextStep?.Trim().Length ?? 0) > NextStepMaxLength)
        {
            return $"Sonraki adım en fazla {NextStepMaxLength} karakter olabilir.";
        }

        if (request.MeetingDate != originalMeetingDate)
        {
            if (request.MeetingDate > today)
            {
                return "Görüşme tarihi ileri bir tarih olamaz.";
            }
            if (request.MeetingDate < today.AddYears(-MaxPastYears))
            {
                return "Görüşme tarihi bir yıldan eski olamaz.";
            }
        }

        if (request.RequiresFollowUp)
        {
            var reason = request.FollowUpReason?.Trim() ?? "";
            if (reason.Length == 0)
            {
                return "Takip nedenini yazın.";
            }
            if (reason.Length > FollowUpReasonMaxLength)
            {
                return $"Takip nedeni en fazla {FollowUpReasonMaxLength} karakter olabilir.";
            }
        }

        if (request.NextMeetingDate is { } next)
        {
            if (!request.RequiresFollowUp)
            {
                return "Sonraki görüşme tarihi yalnızca takip işareti konulduğunda girilebilir.";
            }
            if (next <= request.MeetingDate)
            {
                return "Sonraki görüşme tarihi, görüşme tarihinden sonra olmalıdır.";
            }
        }
        return null;
    }

    /// <summary>Not oluşturulduktan sonraki 24 saat içinde mi? (sınır dahil)</summary>
    public static bool IsWithinDeleteWindow(DateTime createdAtUtc, DateTime nowUtc) =>
        nowUtc - createdAtUtc <= DeleteWindow;

    /// <summary>Boş veya yalnızca boşluk olan isteğe bağlı metinleri null'a çevirir.</summary>
    public static string? Normalize(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>"Diğer" konusu seçildiğinde başlık zorunludur ve en fazla 100 karakter olabilir; başka konularda denetlenmez.</summary>
    public static string? ValidateTopicTitle(Domain.Enums.MeetingTopic topic, string? topicTitle)
    {
        if (topic != Domain.Enums.MeetingTopic.Other)
        {
            return null;
        }
        var trimmed = topicTitle?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "\"Diğer\" konusu için kısa bir konu başlığı yazın.";
        }
        return trimmed.Length > TopicTitleMaxLength
            ? $"Konu başlığı en fazla {TopicTitleMaxLength} karakter olabilir."
            : null;
    }

    /// <summary>Yalnızca "Diğer" konusunda başlık saklanır; diğer konularda gönderilen başlık yok sayılır.</summary>
    public static string? TopicTitleFor(Domain.Enums.MeetingTopic topic, string? topicTitle) =>
        topic == Domain.Enums.MeetingTopic.Other ? Normalize(topicTitle) : null;
}
