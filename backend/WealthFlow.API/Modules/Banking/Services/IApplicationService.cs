using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Enums;

namespace WealthFlow.API.Modules.Banking.Services;

public interface IApplicationService
{
    Task<ApplicationDto> CreateApplicationAsync(Guid userId, CreateApplicationRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<ApplicationListDto>> GetApplicationsAsync(Guid userId, int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default);
    Task<ApplicationDto> GetApplicationAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default);
    Task<ApplicationDto> UpdateApplicationAsync(Guid userId, Guid applicationId, UpdateApplicationRequest request, CancellationToken cancellationToken = default);
    Task<bool> RequestSubmissionOtpAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default);
    Task<ApplicationDto> SubmitApplicationAsync(Guid userId, Guid applicationId, string code, CancellationToken cancellationToken = default);
    Task<ApplicationDto> ResubmitApplicationAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationStatusHistoryDto>> GetApplicationHistoryAsync(Guid userId, Guid applicationId, CancellationToken cancellationToken = default);
    Task<PagedResult<AdminApplicationListDto>> GetAllApplicationsAsync(int pageNumber, int pageSize, ApplicationStatus? status, CancellationToken cancellationToken = default);
    Task<AdminApplicationDetailDto> GetApplicationDetailAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<AdminApplicationDetailDto> ReviewApplicationAsync(Guid adminUserId, Guid applicationId, ReviewApplicationRequest request, CancellationToken cancellationToken = default);
}
