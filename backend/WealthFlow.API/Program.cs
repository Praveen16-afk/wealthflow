using WealthFlow.API.Configuration;
using WealthFlow.API.Data;
using WealthFlow.API.Middleware;
using WealthFlow.API.Modules.Banking.Services;
using WealthFlow.API.Modules.Documents.Services;
using WealthFlow.API.Modules.AISupport.Services;
using System.Text.Json.Serialization;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Register modular configuration extensions
builder.Services.AddDatabaseConfiguration(builder.Configuration);
builder.Services.AddAuthConfiguration(builder.Configuration);
builder.Services.AddVerificationConfiguration(builder.Configuration);
builder.Services.AddCorsConfiguration(builder.Configuration);

builder.Services.AddStorageConfiguration(builder.Configuration);

// HTTP Client for Gemini AI
builder.Services.AddHttpClient<GeminiAIService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
});

// Banking Services
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IApplicationService, ApplicationService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// Document Services
builder.Services.AddScoped<IDocumentService, DocumentService>();

// AI Support Services
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<FallbackAIService>();
builder.Services.AddScoped<IAIService>(services => services.GetRequiredService<GeminiAIService>());

// Framework services
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (builder.Environment.IsDevelopment())
{
    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddOpenApi(OpenApiConfiguration.Configure);
}

var app = builder.Build();

await SeedData.InitializeAsync(app.Services);

// Global Exception Handling Middleware
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // Keep the previous document URL working for imported API clients.
    app.MapOpenApi("/swagger/{documentName}/swagger.json");
    app.MapScalarApiReference(options => options.WithTitle("WealthFlow API Reference"));
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// CORS
app.UseCorsConfiguration();

// Authentication & Authorization pipeline
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Public Health Check Endpoint
app.MapGet("/health", async (ApplicationDbContext dbContext, CancellationToken cancellationToken) =>
{
    var databaseConnected = await dbContext.Database.CanConnectAsync(cancellationToken);
    if (!databaseConnected)
    {
        return Results.Json(new
        {
            status = "Unhealthy",
            timestamp = DateTime.UtcNow,
            version = "1.0.0",
            service = "WealthFlow API"
        }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    return Results.Ok(new
    {
        status = "Healthy",
        timestamp = DateTime.UtcNow,
        version = "1.0.0",
        service = "WealthFlow API"
    });
})
.WithName("HealthCheck")
.WithTags("Health")
.AllowAnonymous();

app.MapControllers();

app.Run();
