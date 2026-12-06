namespace OgrenciDanismanlik.Domain.Enums;

/// <summary>Sistem içi bildirimin türü (rapor F12).</summary>
public enum NotificationType
{
    AppointmentRequested,
    AppointmentApproved,
    AppointmentRejected,
    AppointmentProposed,
    AppointmentProposalAccepted,
    AppointmentCancelled,
    DocumentUploaded,
    DocumentReviewed,
    DocumentCorrectionRequested,

    /// <summary>Danışman bir belge kategorisi açtı ve öğrenciden belge istiyor (8.6).</summary>
    DocumentRequested,
    AdvisorChanged,
    StudentsAssigned,
    AlertsSummary,
    SyncFailed
}
