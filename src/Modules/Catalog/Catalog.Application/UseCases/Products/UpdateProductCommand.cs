using BuildingBlocks.Application.Abstractions;
using Catalog.Application.Common.Interfaces;
using Catalog.Application.DTOs.Product;
using Catalog.Application.Repositories.Commands;
using Catalog.Application.Repositories.Queries.Category;
using Catalog.Contracts.DTOs.Product;
using Catalog.Contracts.UseCases.ProductCases;
using Catalog.Domain.Categories;
using Catalog.Domain.Products;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Catalog.Application.UseCases.Products
{
    public record UpdateProductRequest(UpdateProductCommand Contract)
        : ICommand<ProductDto>, IContractRequest<UpdateProductCommand>;

    /// <summary>
    /// Applies a partial update of an existing product: only provided (non-null)
    /// contract fields change. The image can be replaced (ImageFile) or removed (RemoveImage).
    /// </summary>
    public class UpdateProductCommandHandler : IRequestHandler<UpdateProductRequest, ProductDto>
    {
        private readonly IProductRepository _productRepository;
        private readonly ICategoryQueryRepository _categoryQueryRepository;
        private readonly ICurrentUserService _currentUserContext;
        private readonly IStorageServices _storageServices;
        private readonly ILogger<UpdateProductCommandHandler> _logger;

        public UpdateProductCommandHandler(
            IProductRepository productRepository,
            ICategoryQueryRepository categoryQueryRepository,
            ICurrentUserService currentUserContext,
            IStorageServices storageServices,
            ILogger<UpdateProductCommandHandler> logger)
        {
            _productRepository = productRepository;
            _categoryQueryRepository = categoryQueryRepository;
            _currentUserContext = currentUserContext;
            _storageServices = storageServices;
            _logger = logger;
        }

        public async Task<ProductDto> Handle(UpdateProductRequest request, CancellationToken cancellationToken)
        {
            var contract = request.Contract;

            if (contract.ProductId == Guid.Empty)
                throw new ArgumentException("Product ID is required.", nameof(contract.ProductId));

            var product = await _productRepository.GetByIdAsync(ProductId.FromGuid(contract.ProductId))
                ?? throw new KeyNotFoundException($"Product with id '{contract.ProductId}' was not found.");

            bool changeRequested = false;

            if (!string.IsNullOrWhiteSpace(contract.Name))
            {
                product.Rename(contract.Name);
                changeRequested = true;
            }

            if (contract.SellingPrice.HasValue)
            {
                product.ChangeSellingPrice(contract.SellingPrice.Value);
                changeRequested = true;
            }

            if (contract.CategoryId.HasValue)
            {
                if (contract.CategoryId.Value == Guid.Empty)
                    throw new ArgumentException("Category ID must be a valid value.", nameof(contract.CategoryId));

                var categoryExists = await _categoryQueryRepository.GetByIdAsync(contract.CategoryId.Value, cancellationToken);
                if (categoryExists is null)
                    throw new KeyNotFoundException($"Category with id '{contract.CategoryId}' was not found.");

                product.ChangeCategory(CategoryId.FromGuid(contract.CategoryId.Value));
                changeRequested = true;
            }

            if (contract.Barcode is not null)
            {
                product.ChangeBarcode(contract.Barcode);
                changeRequested = true;
            }

            // ── Image ───────────────────────────────────────────────────────────────
            if (contract.ImageFile is not null)
            {
                // A new file always wins over RemoveImage.
                await _storageServices.UploadProductImageAsync(
                    product.OrganizationId,
                    product.Id.Value,
                    contract.ImageFile,
                    cancellationToken);

                changeRequested = true;
            }
            else if (contract.RemoveImage)
            {
                changeRequested = true;
            }

            if (!changeRequested)
                throw new ArgumentException("At least one property must be provided to update the product.", nameof(request));

            await _productRepository.UpdateAsync(product);

            if (contract.RemoveImage && contract.ImageFile is null)
                await TryDeleteImageAsync(product.OrganizationId, product.Id.Value, cancellationToken);

            return product.ToDto();
        }

        // A failed cleanup must never fail the update itself; it only leaves an unused file behind.
        private async Task TryDeleteImageAsync(Guid organizationId, Guid productId, CancellationToken cancellationToken)
        {
            try
            {
                await _storageServices.DeleteProductImageAsync(organizationId, productId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Failed to delete product image for organization {OrganizationId} and product {ProductId}.",
                    organizationId,
                    productId);
            }
        }
    }
}
