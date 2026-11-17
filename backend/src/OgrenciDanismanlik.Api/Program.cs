using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using OgrenciDanismanlik.Api.Auth;
using OgrenciDanismanlik.Api.OpenApi;
using OgrenciDanismanlik.Application;
using OgrenciDanismanlik.Application.Auth;
using OgrenciDanismanlik.Application.Common;
using OgrenciDanismanlik.Infrastructure;
using OgrenciDanismanlik.Infrastructure.Identity;
using OgrenciDanismanlik.Infrastructure.Obis;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Enum'lar JSON'da sayı yerine metin olarak döner ("Active", "Fall" ...)
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

builder.Services.Configure<AcademicOptions>(builder.Configuration.GetSection(AcademicOptions.SectionName));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Kimlik doğrulama: JWT access token
var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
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

app.UseAuthentication();
app.UseMiddleware<AccountSetupGateMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

await app.Services.SyncObisOnStartupIfEmptyAsync();
await app.Services.SeedDemoUsersIfEnabledAsync();

app.Run();
