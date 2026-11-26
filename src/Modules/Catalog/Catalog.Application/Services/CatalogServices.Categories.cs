using Catalog.Application.UseCases.Categories;
using Catalog.Contracts.DTOs.Category;
using Catalog.Contracts.UseCases.CategoryCases;

namespace Catalog.Application.Services;

public partial class CatalogServices
{
    #region Categories
    public Task<CategoryDto?> RegisterCategoryAsync(RegisterCategoryCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RegisterCategoryRequest(command), cancellationToken);

    public Task<CategoryDto> UpdateCategoryAsync(UpdateCategoryCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new UpdateCategoryRequest(command), cancellationToken);

    public Task<CategoryDto> ActivateCategoryAsync(ActivateCategoryCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new ActivateCategoryRequest(command), cancellationToken);

    public Task<CategoryDto> DeactivateCategoryAsync(DeactivateCategoryCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new DeactivateCategoryRequest(command), cancellationToken);

    public async Task<CategoryDto> RetrieveCategoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Category ID is required.", nameof(id));

        return await _categoryQueryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Category with id '{id}' was not found.");
    }

    public async Task<CategoryDto> RetrieveCategoryByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Category name is required.", nameof(name));

        return await _categoryQueryRepository.GetByNameAsync(name.Trim(), cancellationToken)
            ?? throw new KeyNotFoundException($"Category with name '{name}' was not found.");
    }

    public async Task<IEnumerable<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken = default)
    {
        // Read repositories are scoped to the current Organization. The explicit override is
        // retained for contract compatibility; the previous query record ignored it as well.
        return await _categoryQueryRepository.GetAllAsync(cancellationToken);
    }
    #endregion
}