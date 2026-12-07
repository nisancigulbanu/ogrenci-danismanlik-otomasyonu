using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Application.Emails;
using OgrenciDanismanlik.Application.Students;
using OgrenciDanismanlik.Domain;

namespace OgrenciDanismanlik.Api.Controllers;

/// <summary>
/// Danışmanın öğrencilerine mail göndermesi ve mail şablonları (8.7). Yalnızca danışman gönderir ve yalnızca aktif
/// öğrencilerine; bölüm başkanı öğrenci detayında gönderilenleri salt okunur görür. Öğrenci yalnızca kendi aktif
/// danışmanına yazar (8.8). Kurallar EmailService ve StudentEmailService'tedir.
/// </summary>
public class EmailsController(IEmailService emails, IEmailTemplateService templates, IStudentEmailService studentEmails) : ApiControllerBase
{
    /// <summary>Mail gönderimi açık mı; sınırlar ve kullanılabilecek alanlar ({ad} …).</summary>
    [HttpGet("api/emails/status")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public ActionResult<EmailStatusInfo> Status() => emails.Status();

    /// <summary>
    /// Alıcılar ve her birinin gideceği adres(ler) (8.8): yazma penceresinde konu ve metinden bağımsız gösterilir. Alıcılar
    /// önizlemedeki gibi seçilir; manualAddress yalnızca tek öğrencide.
    /// </summary>
    [HttpPost("api/emails/recipients")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<EmailRecipientList>> Recipients([FromBody] EmailRecipientsRequest request, CancellationToken cancellationToken) =>
        FromResult(await emails.RecipientsAsync(request, await ListFilterAsync(), cancellationToken));

    /// <summary>
    /// Gönderim öncesi özet ve ilk öğrenci için doldurulmuş örnek. studentIds verilmezse alıcılar, sorgu dizesindeki öğrenci
    /// listesi filtrelerine (GET api/students ile aynı parametreler: hazır filtreler ve c koşulları) uyan öğrencilerdir.
    /// </summary>
    [HttpPost("api/emails/preview")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<EmailPreview>> Preview([FromBody] EmailComposeRequest request, CancellationToken cancellationToken) =>
        FromResult(await emails.PreviewAsync(request, await ListFilterAsync(), cancellationToken));

    /// <summary>Maili her öğrenci için kuyruğa yazar; arka planda gönderilir (alıcılar önizlemedeki gibi seçilir).</summary>
    [HttpPost("api/emails")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<EmailBatchItem>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmailBatchItem>> Send([FromBody] EmailComposeRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await emails.SendAsync(request, await ListFilterAsync(), cancellationToken), b => $"/api/emails/{b.Id}");

    /// <summary>
    /// Öğrenci listesi filtreleri sorgu dizesinden, listeyle aynı model bağlayıcıyla okunur. Parametre olarak yazılmaz:
    /// OpenAPI üreticisi POST'taki boş bırakılabilir enum parametresini (FormStatus) paylaşılan şemada "null olabilir"
    /// yazıyor ve web/mobil tiplerini bozuyordu.
    /// </summary>
    private async Task<StudentListQuery> ListFilterAsync()
    {
        var filter = new StudentListQuery();
        await TryUpdateModelAsync(filter, prefix: "",
            new QueryStringValueProvider(BindingSource.Query, Request.Query, CultureInfo.InvariantCulture));
        filter.SetConditions(Request.Query["c"].OfType<string>());
        return filter;
    }

    /// <summary>Danışmanın gönderimleri (otomatik belge hatırlatmaları dahil), en yeni önce.</summary>
    [HttpGet("api/emails")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<PagedResult<EmailBatchItem>>> List(CancellationToken cancellationToken,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        FromResult(await emails.ListAsync(page, pageSize, cancellationToken));

    /// <summary>Gönderim ayrıntısı: metin ve alıcıların durumu (gönderilemeyenler önce).</summary>
    [HttpGet("api/emails/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<EmailBatchDetail>> Get(int id, CancellationToken cancellationToken) =>
        FromResult(await emails.GetAsync(id, cancellationToken));

    /// <summary>Öğrenciye giden mailler (öğrenci detayı): aktif danışman ve bölüm başkanı.</summary>
    [HttpGet("api/students/{studentId:int}/emails")]
    [Authorize(Roles = $"{Roles.Advisor},{Roles.DepartmentAdmin}")]
    public async Task<ActionResult<PagedResult<StudentEmailItem>>> ListForStudent(int studentId, CancellationToken cancellationToken,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        FromResult(await emails.ListForStudentAsync(studentId, page, pageSize, cancellationToken));

    /// <summary>Öğrencinin "Danışmanıma mail" ekranı: açık mı, danışman, sınırlar ve son gönderdikleri (8.8).</summary>
    [HttpGet("api/emails/to-advisor")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<MyAdvisorEmails>> MyAdvisorEmails(CancellationToken cancellationToken) =>
        FromResult(await studentEmails.GetMineAsync(cancellationToken));

    /// <summary>Öğrencinin aktif danışmanına mail (kurumsal adresine; arka planda gider).</summary>
    [HttpPost("api/emails/to-advisor")]
    [Authorize(Roles = Roles.Student)]
    [ProducesResponseType<SentToAdvisorItem>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SentToAdvisorItem>> SendToAdvisor(AdvisorEmailRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await studentEmails.SendAsync(request, cancellationToken), _ => "/api/emails/to-advisor");

    /// <summary>Hazır şablonlar ve danışmanın kendi şablonları.</summary>
    [HttpGet("api/email-templates")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<IReadOnlyList<EmailTemplateItem>>> Templates(CancellationToken cancellationToken) =>
        FromResult(await templates.ListAsync(cancellationToken));

    [HttpPost("api/email-templates")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType<EmailTemplateItem>(StatusCodes.Status201Created)]
    public async Task<ActionResult<EmailTemplateItem>> CreateTemplate(EmailTemplateRequest request, CancellationToken cancellationToken) =>
        FromCreatedResult(await templates.CreateAsync(request, cancellationToken), t => $"/api/email-templates/{t.Id}");

    [HttpPut("api/email-templates/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    public async Task<ActionResult<EmailTemplateItem>> UpdateTemplate(int id, EmailTemplateRequest request, CancellationToken cancellationToken) =>
        FromResult(await templates.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("api/email-templates/{id:int}")]
    [Authorize(Roles = Roles.Advisor)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> DeleteTemplate(int id, CancellationToken cancellationToken) =>
        FromNoContentResult(await templates.DeleteAsync(id, cancellationToken));
}
