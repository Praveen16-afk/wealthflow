using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Services;

namespace WealthFlow.API.Modules.Banking.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IProfileService _profileService;
    private readonly IApplicationService _applicationService;

    public AdminController(IProfileService profileService, IApplicationService applicationService)
    {
        _profileService = profileService;
        _applicationService = applicationService;
    }

    // Customer Profiles
    [HttpGet("profiles")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AdminProfileListItemDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfiles(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _profileService.GetAllProfilesAsync(pageNumber, pageSize, cancellationToken);
        return Ok(ApiResponse<PagedResult<AdminProfileListItemDto>>.SuccessResult(result));
    }

    [HttpGet("profiles/{userId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<AdminProfileDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProfileDetail(Guid userId, CancellationToken cancellationToken)
    {
        var profile = await _profileService.GetProfileDetailAsync(userId, cancellationToken);
        return Ok(ApiResponse<AdminProfileDetailDto>.SuccessResult(profile));
    }

    // Applications
    [HttpGet("applications")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AdminApplicationListDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApplications(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] WealthFlow.API.Modules.Banking.Enums.ApplicationStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _applicationService.GetAllApplicationsAsync(pageNumber, pageSize, status, cancellationToken);
        return Ok(ApiResponse<PagedResult<AdminApplicationListDto>>.SuccessResult(result));
    }

    [HttpGet("applications/{applicationId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<AdminApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApplicationDetail(Guid applicationId, CancellationToken cancellationToken)
    {
        var application = await _applicationService.GetApplicationDetailAsync(applicationId, cancellationToken);
        return Ok(ApiResponse<AdminApplicationDetailDto>.SuccessResult(application));
    }

    [HttpPost("applications/{applicationId:guid}/review")]
    [ProducesResponseType(typeof(ApiResponse<AdminApplicationDetailDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReviewApplication(Guid applicationId, [FromBody] ReviewApplicationRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var application = await _applicationService.ReviewApplicationAsync(userId, applicationId, request, cancellationToken);
        return Ok(ApiResponse<AdminApplicationDetailDto>.SuccessResult(application, "Application reviewed successfully."));
    }

    private Guid GetUserId()
    {
        var subClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            throw new UnauthorizedException("User identity could not be verified from token claims.");
        }
        return userId;
    }
}