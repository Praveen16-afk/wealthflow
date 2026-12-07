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
[Route("api/tickets")]
[Authorize]
public class TicketController : ControllerBase
{
    private readonly ITicketService _ticketService;

    public TicketController(ITicketService ticketService)
    {
        _ticketService = ticketService;
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ProducesResponseType(typeof(ApiResponse<TicketDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateTicket([FromBody] CreateTicketRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var ticket = await _ticketService.CreateTicketAsync(userId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<TicketDto>.SuccessResult(ticket, "Ticket created successfully."));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<TicketListDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTickets(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] TicketStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var isSupportAgent = User.IsInRole("SupportAgent") || User.IsInRole("Admin");
        var result = await _ticketService.GetTicketsAsync(userId, isSupportAgent, pageNumber, pageSize, status, cancellationToken);
        return Ok(ApiResponse<PagedResult<TicketListDto>>.SuccessResult(result));
    }

    [HttpGet("{ticketId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<TicketDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTicket(Guid ticketId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var isSupportAgent = User.IsInRole("SupportAgent") || User.IsInRole("Admin");
        var ticket = await _ticketService.GetTicketAsync(userId, isSupportAgent, ticketId, cancellationToken);
        return Ok(ApiResponse<TicketDto>.SuccessResult(ticket));
    }

    [HttpPut("{ticketId:guid}/status")]
    [Authorize(Roles = "SupportAgent,Admin")]
    [ProducesResponseType(typeof(ApiResponse<TicketDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateTicketStatus(Guid ticketId, [FromBody] UpdateTicketStatusRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var ticket = await _ticketService.UpdateTicketStatusAsync(userId, ticketId, request, cancellationToken);
        return Ok(ApiResponse<TicketDto>.SuccessResult(ticket, "Ticket status updated successfully."));
    }

    [HttpPost("{ticketId:guid}/messages")]
    [ProducesResponseType(typeof(ApiResponse<TicketMessageDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddMessage(Guid ticketId, [FromBody] AddMessageRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var isSupportAgent = User.IsInRole("SupportAgent") || User.IsInRole("Admin");
        var message = await _ticketService.AddMessageAsync(userId, ticketId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<TicketMessageDto>.SuccessResult(message, "Message added successfully."));
    }

    [HttpPost("{ticketId:guid}/assign")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignTicket(Guid ticketId, [FromBody] AssignTicketRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        await _ticketService.AssignTicketAsync(userId, ticketId, request.AssigneeUserId, cancellationToken);
        return Ok(ApiResponse<string>.SuccessResult("Ticket assigned successfully."));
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

public record AssignTicketRequest(Guid AssigneeUserId);