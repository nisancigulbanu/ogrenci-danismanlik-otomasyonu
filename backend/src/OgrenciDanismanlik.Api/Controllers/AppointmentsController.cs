using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Randevu talepleri ve randevular (rapor F9, Senaryo 3). Rol kontrolü burada kaba olarak yapılır; asıl kurallar
/// (aktif danışman, randevunun tarafı olmak, durum geçişleri, çakışma) AppointmentService ve AppointmentRules'tadır.
/// Not: sınıf ve metot üzerindeki [Authorize] nitelikleri VE ile birleştiği için roller her metotta ayrı yazılır.
/// </summary>
public class AppointmentsController(IAppointmentService appointments, IAppointmentAcknowledgementService acknowledgements)
    : ApiControllerBase
{
    private const string StudentOrAdvisor = $"{Roles.Student},{Roles.Advisor}";

    /// <summary>
    /// Bir haftanın randevu dilimleri: öğrenci için aktif danışmanının, danışman için kendisinin.
    /// weekStart verilmezse bu hafta; gezinilebilecek aralığın dışındaysa en yakın haftaya çekilir.
    /// </summary>
    [HttpGet("api/appointment-slots")]
    [Authorize(Roles = StudentOrAdvisor)]
    public async Task<ActionResult<AppointmentSlots>> Slots([FromQuery] DateOnly? weekStart, CancellationToken cancellationToken) =>
        FromResult(await appointments.GetSlotsAsync(weekStart, cancellationToken));

    /// <summary>
    /// Kullanıcının görebileceği randevular (öğrenci: kendisi; danışman: aktif öğrencileri). studentId danışman ve
    /// bölüm yetkilisi içindir; bölüm yetkilisi yalnızca studentId ile, kendi bölümündeki öğrenci için salt okunur görür.
    /// from / to (isteğe bağlı, iki uç dahil) randevu tarihine göre süzer; from, to'dan sonraysa 400 döner.
    /// </summary>
    [HttpGet("api/appointments")]
    [Authorize(Roles = $"{StudentOrAdvisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<PagedResult<AppointmentItem>>> List(
        CancellationToken cancellationToken,
        [FromQuery] AppointmentView view = AppointmentView.All,
        [FromQuery] int? studentId = null,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        FromResult(await appointments.ListAsync(view, studentId, from, to, page, pageSize, cancellationToken));

    /// <summary>Öğrencinin randevu talebi; danışman öğrencinin aktif danışmanıdır. Dolu saat 409 döner.</summary>
    [HttpPost("api/appointments")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Create(CreateAppointmentRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await appointments.CreateAsync(request, cancellationToken), a => $"/api/appointments/{a.Id}");

    [HttpPost("api/appointments/{id:int}/approve")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Approve(int id, CancellationToken cancellationToken) =>
        FromResult(await appointments.ApproveAsync(id, cancellationToken));

    [HttpPost("api/appointments/{id:int}/reject")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Reject(int id, AppointmentNoteRequest request, CancellationToken cancellationToken) =>
        FromResult(await appointments.RejectAsync(id, request, cancellationToken));

    /// <summary>Danışman başka bir saat önerir; öğrenci kabul edince randevu onaylanır.</summary>
    [HttpPost("api/appointments/{id:int}/propose")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Propose(int id, ProposeAppointmentRequest request, CancellationToken cancellationToken) =>
        FromResult(await appointments.ProposeAsync(id, request, cancellationToken));

    /// <summary>
    /// Öğrencinin henüz "Okudum, anladım" demediği onay ve saat değişikliği bildirimleri; web bunları kapatılamayan
    /// bir kutuda gösterir (Salı revizyonu, madde 3).
    /// </summary>
    [HttpGet("api/appointments/acknowledgements")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<IReadOnlyList<AppointmentAcknowledgementItem>>> PendingAcknowledgements(CancellationToken cancellationToken) =>
        FromResult(await acknowledgements.ListPendingAsync(cancellationToken));

    /// <summary>
    /// Öğrenci onay / saat değişikliği bildirimini okuduğunu onaylar. Gövdede kutuda gördüğü saat gelir; saat bu arada
    /// yeniden değiştiyse 409 döner ve öğrenci yeni saati görür.
    /// </summary>
    [HttpPost("api/appointments/{id:int}/acknowledge")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Acknowledge(int id, AcknowledgeAppointmentRequest request, CancellationToken cancellationToken) =>
        FromNoContentResult(await acknowledgements.AcknowledgeAsync(id, request, cancellationToken));

    /// <summary>Öğrenci danışmanın önerdiği saati kabul eder.</summary>
    [HttpPost("api/appointments/{id:int}/accept")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Accept(int id, CancellationToken cancellationToken) =>
        FromResult(await appointments.AcceptAsync(id, cancellationToken));

    /// <summary>İptal: öğrenci açık talebini veya onaylı randevusunu, danışman onaylı randevuyu (açıklamayla) iptal eder.</summary>
    [HttpPost("api/appointments/{id:int}/cancel")]
    [Authorize(Roles = StudentOrAdvisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Cancel(int id, AppointmentNoteRequest request, CancellationToken cancellationToken) =>
        FromResult(await appointments.CancelAsync(id, request, cancellationToken));

    /// <summary>Görüşme yapıldı (yalnızca randevu saati geldikten sonra).</summary>
    [HttpPost("api/appointments/{id:int}/complete")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> Complete(int id, CancellationToken cancellationToken) =>
        FromResult(await appointments.CompleteAsync(id, cancellationToken));

    /// <summary>Öğrenci gelmedi (yalnızca randevu saati geldikten sonra).</summary>
    [HttpPost("api/appointments/{id:int}/no-show")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<AppointmentItem>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentItem>> NoShow(int id, CancellationToken cancellationToken) =>
        FromResult(await appointments.MarkNoShowAsync(id, cancellationToken));
}
