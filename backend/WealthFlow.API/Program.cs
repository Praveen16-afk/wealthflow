using WealthFlow.API.Configuration;
using WealthFlow.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Register modular configuration extensions
builder.Services.AddDatabaseConfiguration(builder.Configuration);
builder.Services.AddCorsConfiguration(builder.Configuration);
builder.Services.AddSwaggerConfiguration();

// Framework services
builder.Services.AddControllers();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Global Exception Handling Middleware
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Swagger UI
app.UseSwaggerConfiguration(app.Environment);

app.UseHttpsRedirection();

// CORS
app.UseCorsConfiguration();

// Authentication & Authorization pipeline
app.UseAuthentication();
app.UseAuthorization();

// Public Health Check Endpoint
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    timestamp = DateTime.UtcNow,
    version = "1.0.0",
    service = "WealthFlow API"
}))
.WithName("HealthCheck")
.WithTags("Health")
.AllowAnonymous();

app.MapControllers();

app.Run();
