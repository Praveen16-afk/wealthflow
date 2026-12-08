using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Identity.Services;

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
            VerificationRateLimitException limited => (HttpStatusCode.TooManyRequests, limited.Message, new List<string>()),
            VerificationUnavailableException unavailable => (HttpStatusCode.ServiceUnavailable, unavailable.Message, new List<string>()),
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
            ConflictException conflict => (
                HttpStatusCode.Conflict,
                conflict.Message,
                new List<string> { conflict.Message }
            ),
            DbUpdateConcurrencyException => (
                HttpStatusCode.Conflict,
                "This record changed while you were working. Reload it before trying again.",
                new List<string>()
            ),
            UnauthorizedException unauthorized => (
                HttpStatusCode.Unauthorized,
                unauthorized.Message,
                new List<string> { unauthorized.Message }
            ),
            UnauthorizedAccessException unauthorizedAccess => (
                HttpStatusCode.Unauthorized,
                unauthorizedAccess.Message,
                new List<string> { unauthorizedAccess.Message }
            ),
            ValidationException validation => (
                HttpStatusCode.BadRequest,
                validation.Message,
                validation.Errors
            ),
            PostgresException postgresException => (
                HttpStatusCode.ServiceUnavailable,
                "The database is temporarily unavailable.",
                _environment.IsDevelopment()
                    ? new List<string> { $"PostgreSQL {postgresException.SqlState}" }
                    : new List<string> { "Please try again later." }
            ),
            NpgsqlException => (
                HttpStatusCode.ServiceUnavailable,
                "The database is temporarily unavailable.",
                new List<string> { "Please try again later." }
            ),
            _ => (
                HttpStatusCode.InternalServerError,
                "An unexpected server error occurred.",
                _environment.IsDevelopment()
                    ? new List<string> { exception.Message }
                    : new List<string> { "An internal error occurred. Please try again later." }
            )
        };

        context.Response.StatusCode = (int)statusCode;

        var response = ApiResponse<object>.FailureResult(message, errors);
        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        return context.Response.WriteAsync(JsonSerializer.Serialize(response, jsonOptions));
    }
}
