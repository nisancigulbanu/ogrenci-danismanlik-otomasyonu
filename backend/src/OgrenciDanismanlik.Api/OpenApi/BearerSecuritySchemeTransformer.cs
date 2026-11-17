using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OgrenciDanismanlik.Api.OpenApi;

/// <summary>OpenAPI dokümanına JWT (Bearer) tanımını ekler; Scalar'da token girilerek korumalı endpoint'ler denenebilir.</summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public const string SchemeName = "Bearer";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "/api/auth/login yanıtındaki accessToken değeri"
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
        });
        return Task.CompletedTask;
    }
}
