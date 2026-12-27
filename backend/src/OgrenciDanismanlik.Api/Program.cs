using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Api.OpenApi;
using OgrenciDanismanlik.Application;
using OgrenciDanismanlik.Application.Appointments;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Infrastructure;
using OgrenciDanismanlik.Infrastructure.Identity;
using OgrenciDanismanlik.Infrastructure.Obis;
using OgrenciDanismanlik.Infrastructure.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// JSON ayarları: enum'lar metin ("Active", "Fall" ...), sayılar yalnızca sayı olarak kabul edilir.
// Hem controller'lara hem OpenAPI tanımına (web'deki TypeScript tipleri buradan üretilir) aynı ayar uygulanır.
static void ConfigureJson(JsonSerializerOptions options)
{
    options.Converters.Add(new JsonStringEnumConverter());
    options.NumberHandling = JsonNumberHandling.Strict;
}
builder.Services.AddControllers().AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

builder.Services.Configure<AcademicOptions>(builder.Configuration.GetSection(AcademicOptions.SectionName));
builder.Services.Configure<AppointmentOptions>(builder.Configuration.GetSection(AppointmentOptions.SectionName));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Kimlik doğrulama: JWT access token
var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.Configure<WebAuthOptions>(builder.Configuration.GetSection(WebAuthOptions.SectionName));
builder.Services.AddSingleton<WebAuthCookies>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;   // claim adları token'daki gibi kalsın ("sub", "role" ...)
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = authOptions.Issuer,
            ValidAudience = authOptions.Audience,
            IssuerSigningKey = JwtTokenService.CreateSigningKey(authOptions),
            NameClaimType = AppClaimTypes.DisplayName,
            RoleClaimType = AppClaimTypes.Role,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

// Varsayılan olarak her endpoint giriş gerektirir; herkese açık olanlar [AllowAnonymous] ile işaretlenir
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // API'yi tarayıcıdan denemek için: /scalar
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseMiddleware<WebOriginGuardMiddleware>();

app.UseAuthentication();
app.UseMiddleware<AccountSetupGateMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

// Saat dilimi ayarı geçersizse uygulama açılışta hemen hata versin (ilk istekte değil)
_ = app.Services.GetRequiredService<IAppClock>();

// Geliştirmede ilk açılış (hepsi ayara bağlı, üretimde kapalı): tablolar kurulur, boşsa OBİS'ten veri çekilir,
// örnek görüşme / randevu / belge kayıtları eklenir, uyarılar hesaplanır.
await app.Services.MigrateDatabaseOnStartupAsync();
await app.Services.SyncObisOnStartupIfEmptyAsync();
await app.Services.SeedDemoDataIfEnabledAsync();
await app.Services.EvaluateAlertsOnStartupAsync();

app.Run();
