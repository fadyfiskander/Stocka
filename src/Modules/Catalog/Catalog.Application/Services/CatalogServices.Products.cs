using BuildingBlocks.Application.Abstractions;
using Catalog.Application.Common.Interfaces;
using Catalog.Application.Repositories.Queries.Category;
using Catalog.Application.Repositories.Queries.Product;
using Catalog.Application.UseCases.Products;
using Catalog.Contracts.DTOs.Product;
using Catalog.Contracts.Services;
using Catalog.Contracts.UseCases.ProductCases;
using MediatR;

namespace Catalog.Application.Services;

/// <summary>
/// Public cross-module adapter: the single entry point to the Catalog module.
/// Commands go through the MediatR pipeline (validation and unit-of-work included);
/// queries call the read repositories directly.
/// </summary>
public partial class CatalogServices : ICatalogServices
{
    private readonly IMediator _mediator;
    private readonly IProductQueryRepository _productQueryRepository;
    private readonly ICategoryQueryRepository _categoryQueryRepository;
    private readonly IStorageServices _storageServices;
    private readonly ICurrentUserService _currentUser;

    public CatalogServices(
        IMediator mediator,
        IProductQueryRepository productQueryRepository,
        ICategoryQueryRepository categoryQueryRepository,
        IStorageServices storageServices,
        ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _productQueryRepository = productQueryRepository;
        _categoryQueryRepository = categoryQueryRepository;
        _storageServices = storageServices;
        _currentUser = currentUser;
    }

    #region Products
    public Task<ProductDto?> RegisterProductAsync(RegisterProductCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RegisterProductRequest(command), cancellationToken);

    public Task<ProductDto> UpdateProductAsync(UpdateProductCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new UpdateProductRequest(command), cancellationToken);

    public Task<ProductDto> ActivateProductAsync(ActivateProductCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new ActivateProductRequest(command), cancellationToken);

    public Task<ProductDto> DeactivateProductAsync(DeactivateProductCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new DeactivateProductRequest(command), cancellationToken);

    public async Task<ProductDto> RetrieveProductAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("ProductId cannot be empty.", nameof(id));

        return await _productQueryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Product '{id}' is not found.");
    }

    public async Task<IEnumerable<ProductDto>> RetrieveProductByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Product name is required.", nameof(name));

        return await _productQueryRepository.GetByNameAsync(name.Trim(), cancellationToken);
    }

    public async Task<IEnumerable<ProductDto>> ListProductsAsync(CancellationToken cancellationToken = default)
         => await _productQueryRepository.GetAllAsync(cancellationToken);
    
    public async Task<IEnumerable<ProductDto>> ListProductsByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var productIds = ids
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (productIds.Length == 0)
            return Array.Empty<ProductDto>();

        return await _productQueryRepository.GetByIdsAsync(productIds, cancellationToken);
    }

    public async Task<Stream?> GetProductImageAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException("Product ID is required.", nameof(productId));

        var organizationId = _currentUser.OrganizationId;
        if(organizationId is null)
            throw new InvalidOperationException("Organization ID is not available in the current user context.");

        return await _storageServices.GetProductImageAsync(organizationId.Value, productId, cancellationToken);
    }
    #endregion
}