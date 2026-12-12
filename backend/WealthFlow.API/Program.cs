using WealthFlow.API.Configuration;
using WealthFlow.API.Data;
using WealthFlow.API.Middleware;
using WealthFlow.API.Modules.Banking.Services;
using WealthFlow.API.Modules.Documents.Services;
using WealthFlow.API.Modules.Documents.Configuration;
using WealthFlow.API.Modules.AISupport.Services;
using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register modular configuration extensions
// builder.Services.AddDatabaseConfiguration(builder.Configuration);
// PostgreSQL database
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "PostgreSQL connection string is not configured.");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
        npgsql.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null)));
builder.Services.AddAuthConfiguration(builder.Configuration);
builder.Services.AddVerificationConfiguration(builder.Configuration);

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("WealthFlowCorsPolicy", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});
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
builder.Services.Configure<LocalStorageOptions>(
    builder.Configuration.GetSection(LocalStorageOptions.SectionName));

builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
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
    app.MapScalarApiReference(options => options.WithTitle("WealthFlow API Reference"));
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// CORS
app.UseCors("WealthFlowCorsPolicy");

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
