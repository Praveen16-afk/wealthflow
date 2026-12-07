using WealthFlow.API.Common.Models;
using WealthFlow.API.Modules.Banking.DTOs;

namespace WealthFlow.API.Modules.Banking.Services;

public interface IProductService
{
    Task<PagedResult<ProductListDto>> GetProductsAsync(int pageNumber, int pageSize, string? category, string? search, CancellationToken cancellationToken = default);
    Task<ProductDto> GetProductByIdAsync(Guid productId, CancellationToken cancellationToken = default);
}