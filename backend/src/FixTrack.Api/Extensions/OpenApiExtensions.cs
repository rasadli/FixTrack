using System.Text.Json.Serialization;
using Microsoft.OpenApi;

namespace FixTrack.Api.Extensions;

public static class OpenApiExtensions
{
    private const string DocumentUrl = "/openapi/v1.json";
    private const string BearerSchemeId = "Bearer";

    public static IServiceCollection AddFixTrackOpenApi(this IServiceCollection services)
    {
        // The OpenAPI generator reads these options, not the MVC ones, so enums must be strings here too.
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "FixTrack API";
            document.Info.Description = "Repair, warranty, and return case management (CSCI 3509 final project).";

            // Adds the Authorize button to Swagger UI.
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[BearerSchemeId] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Sign in with POST /api/v1/auth/login and paste data.token here."
            };

            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerSchemeId, document)] = []
            });

            return Task.CompletedTask;
        }));

        return services;
    }

    // Swagger UI at /swagger, reading the built-in OpenAPI document. Development only.
    public static WebApplication MapFixTrackOpenApi(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return app;
        }

        app.MapOpenApi().AllowAnonymous();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(DocumentUrl, "FixTrack API v1");
            options.DocumentTitle = "FixTrack API";
        });

        return app;
    }
}
