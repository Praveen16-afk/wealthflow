using WealthFlow.API.Configuration;
using WealthFlow.API.Data;
using WealthFlow.API.Middleware;
using WealthFlow.API.Modules.Banking.Services;
using WealthFlow.API.Modules.Documents.Services;
using WealthFlow.API.Modules.Documents.Configuration;
using WealthFlow.API.Modules.AISupport.Services;
using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Core;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

var proxy = builder.Configuration["ReverseProxy:KnownProxy"];
if (proxy is not null)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    });
}

if (builder.Configuration["DataProtection:KeysPath"] is { } keysPath)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("WealthFlow")
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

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

builder.Logging.ClearProviders();
builder.Services.AddSerilog(config => config.ReadFrom.Configuration(builder.Configuration)
    .Enrich.With(new SafeLogProperties()));

if (builder.Environment.IsDevelopment())
{
    builder.Services.ConfigureHttpJsonOptions(options =>
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddOpenApi(OpenApiConfiguration.Configure);
}

var app = builder.Build();

await SeedData.InitializeAsync(app.Services);

if (proxy is not null)
    app.UseForwardedHeaders();

app.UseSerilogRequestLogging(options =>
{
    static string Endpoint(HttpContext ctx) => (ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText
        is { } route ? "/" + route.TrimStart('/') : "[unmatched]";

    options.MessageTemplate = "{RequestMethod} {RequestPath} {StatusCode} in {Elapsed:0.0} ms";
    var properties = options.GetMessageTemplateProperties;
    options.GetMessageTemplateProperties = (ctx, _, ms, status) => properties(ctx, Endpoint(ctx), ms, status);
    options.GetLevel = (ctx, ms, error) =>
    {
        var status = ctx.Response.StatusCode;
        if (error != null || status >= 500) return LogEventLevel.Error;
        if (status >= 400 || ms >= 1000) return LogEventLevel.Warning;
        var poll = HttpMethods.IsGet(ctx.Request.Method) && Endpoint(ctx) == "/api/notifications/unread-count";
        return poll && status is >= 200 and < 300 ? LogEventLevel.Debug : LogEventLevel.Information;
    };
});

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

// Caddy serves the frontend and API from the same origin.
if (proxy is null)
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

// EF Core can embed SQL and raw exceptions in the message itself.
file sealed class SafeLogProperties : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory factory)
    {
        if (logEvent.Level < LogEventLevel.Warning) return;
        foreach (var name in new[] { "parameters", "commandText", "error", "newLine", "newline" })
        {
            if (!logEvent.Properties.ContainsKey(name)) continue;
            var value = name is "newLine" or "newline" ? " " : "[redacted]";
            logEvent.AddOrUpdateProperty(factory.CreateProperty(name, value));
        }
        if (logEvent.Exception is { } error)
            logEvent.AddPropertyIfAbsent(factory.CreateProperty("ExceptionType", $" ({error.GetType().Name})"));
    }
}
