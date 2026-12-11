using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Xunit;

public partial class TicketAdviceTests
{
    [PostgresFact]
    public Task ScalarDocumentsPublicAndProtectedOperationsOnlyInDevelopment() => WithTestDatabase(async _ =>
    {
        using var factory = CreateFactory(new GeminiStub());
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        Assert.Contains("scalar", await client.GetStringAsync("/scalar/v1"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html")).StatusCode);
        var json = await client.GetStringAsync("/openapi/v1.json");
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        var paths = root.GetProperty("paths");
        var schemas = root.GetProperty("components").GetProperty("schemas");
        Assert.Equal("string", schemas.GetProperty("ApplicationStatus").GetProperty("type").GetString());
        Assert.True(schemas.TryGetProperty("ApplicationDtoApiResponse", out var applicationResponse));
        var upload = paths.GetProperty("/api/applications/{applicationId}/documents").GetProperty("post");
        Assert.True(upload.GetProperty("requestBody").GetProperty("content").TryGetProperty("multipart/form-data", out var form));
        var download = paths.GetProperty("/api/applications/{applicationId}/documents/{documentId}/download").GetProperty("get");
        var file = download.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json");
        Assert.Equal("binary", file.GetProperty("schema").GetProperty("format").GetString());
        var login = paths.GetProperty("/api/Auth/login").GetProperty("post");
        Assert.False(login.TryGetProperty("security", out var security) && security.GetArrayLength() > 0);
        var applications = paths.GetProperty("/api/applications").GetProperty("get");
        Assert.True(applications.GetProperty("security")[0].TryGetProperty("Bearer", out var requirement));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/applications")).StatusCode);
        using var legacy = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        Assert.Equal(paths.GetRawText(), legacy.RootElement.GetProperty("paths").GetRawText());

        using var staging = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Staging"));
        using var restricted = staging.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        foreach (var route in new[] { "/scalar/v1", "/openapi/v1.json", "/swagger/v1/swagger.json" })
            Assert.Equal(HttpStatusCode.NotFound, (await restricted.GetAsync(route)).StatusCode);
    });
}
