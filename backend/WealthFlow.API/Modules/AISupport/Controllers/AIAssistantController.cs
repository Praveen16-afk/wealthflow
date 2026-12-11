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
    public Task<IActionResult> GenerateSummary(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, service => service.GenerateSummaryAsync(ticketId, cancellationToken), cancellationToken);

    [HttpPost("{ticketId:guid}/suggest-response")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GenerateSuggestedResponse(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, service => service.GenerateSuggestedResponseAsync(ticketId, cancellationToken), cancellationToken);

    [HttpPost("{ticketId:guid}/analyze-sentiment")]
    [ProducesResponseType(typeof(ApiResponse<SentimentAnalysisDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public Task<IActionResult> AnalyzeSentiment(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, service => service.AnalyzeSentimentAsync(ticketId, cancellationToken), cancellationToken);

    [HttpPost("{ticketId:guid}/next-actions")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<NextBestActionDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GenerateNextActions(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, service => service.GenerateNextActionsAsync(ticketId, cancellationToken), cancellationToken);

    [HttpPost("{ticketId:guid}/categorize")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public Task<IActionResult> CategorizeTicket(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, async service => (await service.CategorizeTicketAsync(ticketId, cancellationToken)).ToDisplayString(), cancellationToken);

    [HttpPost("{ticketId:guid}/recommend-priority")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public Task<IActionResult> RecommendPriority(Guid ticketId, CancellationToken cancellationToken) =>
        RunAsync(ticketId, async service => (await service.RecommendPriorityAsync(ticketId, cancellationToken)).ToDisplayString(), cancellationToken);

    private async Task<IActionResult> RunAsync<T>(Guid ticketId, Func<IAIService, Task<T>> generate, CancellationToken token)
    {
        await _ticketService.EnsureTicketAccessAsync(GetUserId(), true, ticketId, token);
        try
        {
            return Ok(ApiResponse<T>.SuccessResult(await generate(_aiService)));
        }
        catch (GeminiUnavailableException ex)
        {
            return Ok(ApiResponse<T>.SuccessResult(await generate(_fallback), ex.Message + " Showing local guidance."));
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
