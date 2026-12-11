using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace WealthFlow.API.Configuration;

internal static class OpenApiConfiguration
{
    internal static void Configure(OpenApiOptions options)
    {
        options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
        // Preserve the existing DTO names used by imported API clients.
        var defaultId = options.CreateSchemaReferenceId;
        options.CreateSchemaReferenceId = info => info.Type.IsGenericType &&
            info.Type.Namespace == "WealthFlow.API.Common.Models" ? ContractName(info.Type) : defaultId(info);

        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (context.JsonTypeInfo.Type.IsEnum)
                schema.Type = JsonSchemaType.String;
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var description = context.Description;
            if (description.ParameterDescriptions.Any(p => p.Type == typeof(IFormFile)) &&
                operation.RequestBody?.Content is { } forms &&
                forms.Remove("application/x-www-form-urlencoded", out var form))
                forms["multipart/form-data"] = form;

            if (description.SupportedResponseTypes.Any(r => r.Type == typeof(FileStreamResult)) &&
                operation.Responses?["200"].Content is { } downloads)
            {
                foreach (var media in downloads.Values.OfType<OpenApiMediaType>())
                    media.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" };
            }
            return Task.CompletedTask;
        });

        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "WealthFlow Banking API";
            document.Info.Version = "v1";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                    Description = "Enter the access token returned by sign-in."
                }
            };
            return Task.CompletedTask;
        });
        options.AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
            {
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
                }];
            }
            return Task.CompletedTask;
        });
    }

    private static string ContractName(Type type) => type.IsGenericType
        ? string.Concat(type.GetGenericArguments().Select(ContractName)) + type.Name.Split('`')[0]
        : type.Name;
}
