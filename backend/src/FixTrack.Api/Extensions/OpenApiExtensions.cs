using System.Text.Json.Serialization;

namespace FixTrack.Api.Extensions;

public static class OpenApiExtensions
{
    private const string DocumentUrl = "/openapi/v1.json";

    public static IServiceCollection AddFixTrackOpenApi(this IServiceCollection services)
    {
        // The OpenAPI generator reads these options, not the MVC ones, so enums must be strings here too.
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "FixTrack API";
            document.Info.Description = "Repair, warranty, and return case management (CSCI 3509 final project).";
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

        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(DocumentUrl, "FixTrack API v1");
            options.DocumentTitle = "FixTrack API";
        });

        return app;
    }
}
