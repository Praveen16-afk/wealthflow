using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WealthFlow.API.Modules.Identity.DTOs;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Banking.Services;

namespace WealthFlow.API.Modules.Banking.Controllers;

[ApiController]
[Route("api/applications")]
[Authorize(Roles = "Customer")]
public class ApplicationController : ControllerBase
{
    private readonly IApplicationService _applicationService;

    public ApplicationController(IApplicationService applicationService)
    {
        _applicationService = applicationService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<ApplicationDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateApplication([FromBody] CreateApplicationRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.CreateApplicationAsync(userId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ApplicationDto>.SuccessResult(application, "Application created successfully."));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ApplicationListDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApplications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] ApplicationStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _applicationService.GetApplicationsAsync(userId, pageNumber, pageSize, status, cancellationToken);
        return Ok(ApiResponse<PagedResult<ApplicationListDto>>.SuccessResult(result));
    }

    [HttpGet("{applicationId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApplication(Guid applicationId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.GetApplicationAsync(userId, applicationId, cancellationToken);
        return Ok(ApiResponse<ApplicationDto>.SuccessResult(application));
    }

    [HttpPut("{applicationId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateApplication(Guid applicationId, [FromBody] UpdateApplicationRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.UpdateApplicationAsync(userId, applicationId, request, cancellationToken);
        return Ok(ApiResponse<ApplicationDto>.SuccessResult(application, "Application updated successfully."));
    }

    [HttpPost("{applicationId:guid}/submission-otp")]
    [EnableRateLimiting("otp-application-send")]
    [ProducesResponseType(typeof(ApiResponse<OtpDelivery>), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> RequestSubmissionOtp(Guid applicationId, CancellationToken cancellationToken)
    {
        var sent = await _applicationService.RequestSubmissionOtpAsync(GetUserId(), applicationId, cancellationToken);
        return Accepted(ApiResponse<OtpDelivery>.SuccessResult(new OtpDelivery(sent),
            sent ? "Check your email for your application submission code." : "Email could not be sent. You can request another code."));
    }

    [HttpPost("{applicationId:guid}/submit")]
    [EnableRateLimiting("otp-application-submit")]
    [ProducesResponseType(typeof(ApiResponse<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitApplication(Guid applicationId, [FromBody] SubmitWithOtpRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.SubmitApplicationAsync(userId, applicationId, request.Code, cancellationToken);
        return Ok(ApiResponse<ApplicationDto>.SuccessResult(application, "Application submitted successfully."));
    }

    [HttpPost("{applicationId:guid}/resubmit")]
    [ProducesResponseType(typeof(ApiResponse<ApplicationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResubmitApplication(Guid applicationId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.ResubmitApplicationAsync(userId, applicationId, cancellationToken);
        return Ok(ApiResponse<ApplicationDto>.SuccessResult(application, "Application resubmitted successfully."));
    }

    [HttpGet("{applicationId:guid}/history")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ApplicationStatusHistoryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApplicationHistory(Guid applicationId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var history = await _applicationService.GetApplicationHistoryAsync(userId, applicationId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ApplicationStatusHistoryDto>>.SuccessResult(history));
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
