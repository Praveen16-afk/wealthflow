using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Services;

public interface IProfileService
{
    Task<ProfileDto> CreateProfileAsync(Guid userId, CreateProfileRequest request, CancellationToken cancellationToken = default);
    Task<ProfileDto> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ProfileDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<AdminProfileListItemDto>> GetAllProfilesAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<AdminProfileDetailDto> GetProfileDetailAsync(Guid userId, CancellationToken cancellationToken = default);
}