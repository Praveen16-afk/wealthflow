using System.Net;
using System.Text.Json;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;

namespace WealthFlow.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An unhandled exception occurred: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, message, errors) = exception switch
        {
            NotFoundException notFound => (
                HttpStatusCode.NotFound,
                notFound.Message,
                new List<string> { notFound.Message }
            ),
            ForbiddenException forbidden => (
                HttpStatusCode.Forbidden,
                forbidden.Message,
                new List<string> { forbidden.Message }
            ),
            ValidationException validation => (
                HttpStatusCode.BadRequest,
                validation.Message,
                validation.Errors
            ),
            UnauthorizedAccessException unauthorized => (
                HttpStatusCode.Unauthorized,
                unauthorized.Message,
                new List<string> { unauthorized.Message }
            ),
            _ => (
                HttpStatusCode.InternalServerError,
                "An unexpected server error occurred.",
                _environment.IsDevelopment()
                    ? new List<string> { exception.Message, exception.StackTrace ?? string.Empty }
                    : new List<string> { "An internal error occurred. Please try again later." }
            )
        };

        context.Response.StatusCode = (int)statusCode;

        var response = ApiResponse<object>.FailureResult(message, errors);
        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        return context.Response.WriteAsync(JsonSerializer.Serialize(response, jsonOptions));
    }
}
