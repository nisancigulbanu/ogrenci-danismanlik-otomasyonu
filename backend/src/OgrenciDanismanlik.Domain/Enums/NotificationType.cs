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
    AdvisorChanged,
    StudentsAssigned,
    AlertsSummary,
    SyncFailed
}
