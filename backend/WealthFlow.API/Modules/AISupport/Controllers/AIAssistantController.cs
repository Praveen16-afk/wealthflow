using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.AISupport.DTOs;
using WealthFlow.API.Modules.AISupport.Enums;
using WealthFlow.API.Modules.AISupport.Services;

namespace WealthFlow.API.Modules.AISupport.Controllers;

[ApiController]
[Route("api/ai/tickets")]
[Authorize(Roles = "SupportAgent,Admin")]
public class AIAssistantController : ControllerBase
{
    private readonly IAIService _aiService;
    private readonly ITicketService _ticketService;
    private readonly FallbackAIService _fallback;

    public AIAssistantController(IAIService aiService, ITicketService ticketService, FallbackAIService fallback)
    {
        _aiService = aiService;
        _ticketService = ticketService;
        _fallback = fallback;
    }

    [HttpPost("{ticketId:guid}/summarize")]
    [ProducesResponseType(typeof(ApiResponse<AISummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GenerateSummary(Guid ticketId, CancellationToken cancellationToken)
    {
        await _ticketService.GetTicketAsync(GetUserId(), true, ticketId, cancellationToken);
        try
        {
            var summary = await _aiService.GenerateSummaryAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<AISummaryDto>.SuccessResult(summary));
        }
        catch (HttpRequestException ex)
        {
            var reason = ex.StatusCode.HasValue ? ex.Message : "Gemini could not generate an analysis. Try again later.";
            var fallback = await _fallback.GenerateSummaryAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<AISummaryDto>.SuccessResult(fallback, reason));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            var fallback = await _fallback.GenerateSummaryAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<AISummaryDto>.SuccessResult(fallback, "Gemini timed out. Try again later."));
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            var fallback = await _fallback.GenerateSummaryAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<AISummaryDto>.SuccessResult(fallback, "Gemini returned an unreadable analysis. Review the ticket manually or try again."));
        }
    }
    [HttpPost("{ticketId:guid}/suggest-response")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GenerateSuggestedResponse(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetUserId();
            var isStaff = User.IsInRole("Admin") || User.IsInRole("SupportAgent");
            await _ticketService.GetTicketAsync(userId, isStaff, ticketId, cancellationToken);

            var response = await _aiService.GenerateSuggestedResponseAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<string>.SuccessResult(response));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult("AI service is not configured."));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service unavailable: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service error: {ex.Message}"));
        }
    }

    [HttpPost("{ticketId:guid}/analyze-sentiment")]
    [ProducesResponseType(typeof(ApiResponse<SentimentAnalysisDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AnalyzeSentiment(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetUserId();
            var isStaff = User.IsInRole("Admin") || User.IsInRole("SupportAgent");
            await _ticketService.GetTicketAsync(userId, isStaff, ticketId, cancellationToken);

            var sentiment = await _aiService.AnalyzeSentimentAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<SentimentAnalysisDto>.SuccessResult(sentiment));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult("AI service is not configured."));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service unavailable: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service error: {ex.Message}"));
        }
    }

    [HttpPost("{ticketId:guid}/next-actions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<NextBestActionDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GenerateNextActions(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetUserId();
            var isStaff = User.IsInRole("Admin") || User.IsInRole("SupportAgent");
            await _ticketService.GetTicketAsync(userId, isStaff, ticketId, cancellationToken);

            var actions = await _aiService.GenerateNextActionsAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<IReadOnlyList<NextBestActionDto>>.SuccessResult(actions));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult("AI service is not configured."));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service unavailable: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service error: {ex.Message}"));
        }
    }

    [HttpPost("{ticketId:guid}/categorize")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CategorizeTicket(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetUserId();
            var isStaff = User.IsInRole("Admin") || User.IsInRole("SupportAgent");
            await _ticketService.GetTicketAsync(userId, isStaff, ticketId, cancellationToken);

            var category = await _aiService.CategorizeTicketAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<string>.SuccessResult(category.ToDisplayString()));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult("AI service is not configured."));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service unavailable: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service error: {ex.Message}"));
        }
    }

    [HttpPost("{ticketId:guid}/recommend-priority")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RecommendPriority(Guid ticketId, CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetUserId();
            var isStaff = User.IsInRole("Admin") || User.IsInRole("SupportAgent");
            await _ticketService.GetTicketAsync(userId, isStaff, ticketId, cancellationToken);

            var priority = await _aiService.RecommendPriorityAsync(ticketId, cancellationToken);
            return Ok(ApiResponse<string>.SuccessResult(priority.ToDisplayString()));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("API key"))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult("AI service is not configured."));
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service unavailable: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult($"AI service error: {ex.Message}"));
        }
    }

    private Guid GetUserId()
    {
        var subClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            throw new UnauthorizedException("User identity could not be verified from token claims.");
        }
        return userId;
    }
}
