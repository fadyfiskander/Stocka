using Catalog.Application.Common.Interfaces;
using Catalog.Application.DTOs.Category;
using Catalog.Application.Repositories.Commands;
using Catalog.Contracts.DTOs.Category;
using Catalog.Contracts.UseCases.CategoryCases;
using Catalog.Domain.Categories;
using MediatR;

namespace Catalog.Application.UseCases.Categories
{
    public record DeactivateCategoryRequest(DeactivateCategoryCommand Contract)
        : ICommand<CategoryDto>, IContractRequest<DeactivateCategoryCommand>;

    /// <summary>
    /// Deactivates an existing category (non-destructive; history is kept).
    /// </summary>
    public class DeactivateCategoryCommandHandler : IRequestHandler<DeactivateCategoryRequest, CategoryDto>
    {
        private readonly ICategoryRepository _categoryRepository;

        public DeactivateCategoryCommandHandler(ICategoryRepository categoryRepository)
        {
            _categoryRepository = categoryRepository;
        }

        public async Task<CategoryDto> Handle(DeactivateCategoryRequest request, CancellationToken cancellationToken)
        {
            if (request.Contract.CategoryId == Guid.Empty)
                throw new ArgumentException("Category ID is required.", nameof(request.Contract.CategoryId));

            var category = await _categoryRepository.GetByIdAsync(CategoryId.FromGuid(request.Contract.CategoryId))
                ?? throw new KeyNotFoundException($"Category with id '{request.Contract.CategoryId}' was not found.");

            category.UpdateActive(false);

            await _categoryRepository.UpdateAsync(category);

            return category.ToDto();
        }
    }
}
