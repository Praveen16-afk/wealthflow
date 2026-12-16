using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Exceptions;
using WealthFlow.API.Common.Models;
using WealthFlow.API.Data;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.DTOs;
using WealthFlow.API.Modules.Banking.Services;

namespace WealthFlow.API.Modules.Banking.Services;

public class ProductService : IProductService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<ProductService> _logger;

    public ProductService(ApplicationDbContext dbContext, ILogger<ProductService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<ProductListDto>> GetProductsAsync(int pageNumber, int pageSize, string? category, string? search, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;
        if (pageSize > 100) pageSize = 100;

        var query = _dbContext.Products
            .Where(p => p.IsActive)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(p => p.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchTerm = search.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(searchTerm) ||
                                     p.Code.ToLower().Contains(searchTerm) ||
                                     (p.Description != null && p.Description.ToLower().Contains(searchTerm)));
        }

        query = query.OrderBy(p => p.Category).ThenBy(p => p.Name);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductListDto(
                p.Id,
                p.Name,
                p.Code,
                p.Category,
                p.MinAmount,
                p.MaxAmount,
                p.InterestRate,
                p.RiskLevel,
                p.IsActive
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductListDto>
        {
            Items = items,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<ProductDto> GetProductByIdAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await _dbContext.Products
            .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive, cancellationToken);

        if (product == null)
        {
            throw new NotFoundException("Product not found.");
        }

        return new ProductDto(
            product.Id,
            product.Name,
            product.Code,
            product.Description,
            product.Category,
            product.MinAmount,
            product.MaxAmount,
            product.InterestRate,
            product.RiskLevel,
            product.EligibilityRequirements,
            product.IsActive,
            product.CreatedAt
        );
    }
}