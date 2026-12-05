using BuildingBlocks.Application.Abstractions;
using Catalog.Application.Common.Interfaces;
using Catalog.Application.DTOs.Product;
using Catalog.Application.Repositories.Commands;
using Catalog.Contracts.DTOs.Product;
using Catalog.Contracts.UseCases.ProductCases;
using Catalog.Domain.Categories;
using Catalog.Domain.Products;
using MediatR;

namespace Catalog.Application.UseCases.Products
{
    public record RegisterProductRequest(RegisterProductCommand Contract)
        : ICommand<ProductDto?>, IContractRequest<RegisterProductCommand>;

    /// <summary>
    /// Creates the product through the domain factory (which enforces name/price invariants)
    /// and returns the created product data transfer object.
    /// </summary>
    public class RegisterProductCommandHandler : IRequestHandler<RegisterProductRequest, ProductDto?>
    {
        private readonly IProductRepository _productRepository;
        private readonly ICurrentUserService _currentUserContext;
        private readonly IStorageServices _storageServices;

        public RegisterProductCommandHandler(IProductRepository productRepository, ICurrentUserService currentUserContext, IStorageServices storageServices)
        {
            _productRepository = productRepository;
            _currentUserContext = currentUserContext;
            _storageServices = storageServices;
        }

        public async Task<ProductDto?> Handle(RegisterProductRequest request, CancellationToken cancellationToken)
        {
            // Business validations
            if (string.IsNullOrWhiteSpace(request.Contract.Name))
                throw new ArgumentException("Name cannot be empty.", nameof(request.Contract.Name));

            if (request.Contract.CategoryId == Guid.Empty)
                throw new ArgumentException("Category ID cannot be empty.", nameof(request.Contract.CategoryId));

            if (request.Contract.SellingPrice < 0)
                throw new ArgumentOutOfRangeException(nameof(request.Contract.SellingPrice), "Selling price cannot be negative.");

            var organizationId = _currentUserContext.OrganizationId;

            if (organizationId is null)
                throw new ArgumentNullException("organizationId is null, organizationId cannot be null");

            // Ensure basic business rules before creating entity
            var product = Product.Create(
                organizationId.Value,
                CategoryId.FromGuid(request.Contract.CategoryId),
                request.Contract.Name.Trim(),
                request.Contract.SellingPrice,
                string.IsNullOrWhiteSpace(request.Contract.Barcode) ? null : request.Contract.Barcode.Trim());

            if (request.Contract.ImageFile != null)
            {
                var imagePath = await _storageServices.UploadProductImageAsync(
                    organizationId.Value,
                    product.Id.Value,
                    request.Contract.ImageFile,
                    cancellationToken);

                product.ChangeImage(imagePath);
            }
                
            await _productRepository.AddAsync(product);

            return product.ToDto();
        }
    }
}
