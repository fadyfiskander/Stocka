using BuildingBlocks.Application.Common.Models;
using Catalog.Contracts.Services;
using Inventory.Application.Repositories.Queries;
using Inventory.Application.UseCases.BatchCases;
using Inventory.Contracts.DTOs.Batch;
using Inventory.Contracts.DTOs.StockMovement;
using Inventory.Contracts.UseCases.BatchCases;
using Inventory.Domain.Batches;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Services;

public partial class InventoryServices
{
    #region Batch commands (through the MediatR pipeline)

    public Task<BatchDto> RegisterBatchAsync(RegisterBatchCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RegisterBatchRequest(command), cancellationToken);

    #endregion

    #region Batch queries (direct repository access)

    public async Task<BatchDetailsDto> RetrieveBatchAsync(RetrieveBatchQuery query, CancellationToken cancellationToken = default)
    {
        if (query.BatchId == Guid.Empty)
            throw new ArgumentException("Batch ID cannot be empty.", nameof(query.BatchId));

        var batch = await _batchQueryRepository.GetByIdAsync(BatchId.From(query.BatchId), cancellationToken)
            ?? throw new KeyNotFoundException($"Batch '{query.BatchId}' was not found.");

        var quantityInWarehouses = await _warehouseBatchQueryRepository.GetTotalQuantityInWarehousesAsync(
            BatchId.From(batch.Id), cancellationToken);

        return new BatchDetailsDto(
            batch.Id,
            batch.ProductId,
            batch.PurchaseItemId,
            batch.OrganizationId,
            batch.InitialQuantity,
            batch.RemainingQuantity,
            batch.InitialQuantity - batch.RemainingQuantity,
            quantityInWarehouses,
            batch.RemainingQuantity == 0,
            batch.UnitCost,
            batch.InitialQuantity * batch.UnitCost,
            batch.RemainingQuantity * batch.UnitCost,
            batch.CreatedAt);
    }

    public async Task<PaginatedResult<BatchDto>> ListBatchesAsync(ListBatchesQuery query, CancellationToken cancellationToken = default)
    {
        var page = Page(query.Page);
        var pageSize = Size(query.PageSize);

        if (query.WarehouseId.HasValue && query.WarehouseId.Value != Guid.Empty)
        {
            var warehouseBatches = await _batchQueryRepository.GetByWarehouseAsync(WarehouseId.From(query.WarehouseId.Value), cancellationToken);
            return await AddProductNamesAsync(warehouseBatches.ToPaginated(page, pageSize), cancellationToken);
        }

        if (query.ProductId.HasValue && query.ProductId.Value != Guid.Empty)
            return await AddProductNamesAsync(
                await _batchQueryRepository.GetByProductAsync(query.ProductId.Value, page, pageSize, cancellationToken),
                cancellationToken);

        if (query.PurchaseItemId.HasValue && query.PurchaseItemId.Value != Guid.Empty)
            return await AddProductNamesAsync(
                await _batchQueryRepository.GetByPurchaseItemAsync(query.PurchaseItemId.Value, page, pageSize, cancellationToken),
                cancellationToken);

        var batches = await _batchQueryRepository.GetAllPagedAsync(page, pageSize, cancellationToken);
        return await AddProductNamesAsync(batches, cancellationToken);
    }

    public async Task<PaginatedResult<BatchDto>> ListUnallocatedBatchesAsync(ListUnallocatedBatchesQuery query, CancellationToken cancellationToken = default)
    {
        var page = Page(query.Page);
        var pageSize = Size(query.PageSize);

        var batches = await _batchQueryRepository.GetUnallocatedAsync(cancellationToken);
        return await AddProductNamesAsync(batches.ToPaginated(page, pageSize), cancellationToken);
    }

    public async Task<IEnumerable<StockMovementDto>> RetrieveBatchMovementHistoryAsync(RetrieveBatchMovementHistoryQuery query, CancellationToken cancellationToken = default)
    {
        if (query.BatchId == Guid.Empty)
            throw new ArgumentException("Batch ID cannot be empty.", nameof(query.BatchId));

        // Existence check scoped to the current Organization (cross-Organization => not found).
        return await _stockMovementQueryRepository.GetByBatchAsync(BatchId.From(query.BatchId), cancellationToken);
    }

    private async Task<PaginatedResult<BatchDto>> AddProductNamesAsync(
        PaginatedResult<BatchProductGuidDto> batches,
        CancellationToken cancellationToken)
    {
        var productIds = batches.Items
            .Select(batch => batch.ProductId)
            .Distinct()
            .ToArray();

        var products = await _catalogServices.ListProductsByIdsAsync(
            productIds,
            cancellationToken);

        var productNames = products.ToDictionary(product => product.Id, product => product.Name);
        var items = batches.Items.Select(batch => new BatchDto(
            batch.Id,
            productNames.GetValueOrDefault(batch.ProductId, "Product not found."),
            batch.PurchaseItemId,
            batch.OrganizationId,
            batch.InitialQuantity,
            batch.RemainingQuantity,
            batch.UnitCost,
            batch.CreatedAt)).ToList();

        return new PaginatedResult<BatchDto>(items, batches.TotalCount, batches.Page, batches.PageSize);
    }

    #endregion
}
