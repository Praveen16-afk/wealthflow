using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace WealthFlow.API.Configuration;

internal static class OpenApiConfiguration
{
    internal static void Configure(OpenApiOptions options)
    {
        // Configure API metadata and JWT authentication
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "WealthFlow Banking API";
            document.Info.Version = "v1";

            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes =
                new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["Bearer"] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "Enter your access token."
                    }
                };

            return Task.CompletedTask;
        });

        // Document endpoints that require authentication
        options.AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;

            if (metadata.OfType<IAuthorizeData>().Any() &&
                !metadata.OfType<IAllowAnonymous>().Any())
            {
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
                }];
            }

            return Task.CompletedTask;
        });
    }
}
