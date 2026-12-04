using BuildingBlocks.Application.Abstractions;
using BuildingBlocks.Application.Common.Models;
using Inventory.Application.Repositories.Queries;
using Inventory.Application.UseCases.StockCases;
using Inventory.Contracts.DTOs.Reports;
using Inventory.Contracts.DTOs.Stock;
using Inventory.Contracts.DTOs.StockMovement;
using Inventory.Contracts.UseCases.StockCases;
using Inventory.Domain.Batches;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Services;

public partial class InventoryServices
{
    #region Stock commands (through the MediatR pipeline)

    public Task<AdjustmentResultDto> AdjustStockAsync(AdjustStockCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new AdjustStockRequest(command), cancellationToken);

    public Task<AllocateStockResultDto> AllocateStockAsync(AllocateStockCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new AllocateStockRequest(command), cancellationToken);

    public Task<TransferStockResultDto> TransferStockAsync(TransferStockCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new TransferStockRequest(command), cancellationToken);

    public Task<StockMovementDto> WriteOffDamagedStockAsync(WriteOffDamagedStockCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new WriteOffDamagedStockRequest(command), cancellationToken);

    public Task<StockMovementDto> ReverseStockMovementAsync(ReverseStockMovementCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new ReverseStockMovementRequest(command), cancellationToken);

    public Task<StockMovementDto> RecordSaleOutAsync(RecordSaleOutCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RecordSaleOutRequest(command), cancellationToken);

    public Task<StockMovementDto> RecordCustomerReturnAsync(RecordCustomerReturnCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RecordCustomerReturnRequest(command), cancellationToken);

    #endregion

    #region Stock queries (direct repository access)

    public async Task<PaginatedResult<StockMovementDto>> ListMovementsAsync(ListMovementsQuery query, CancellationToken cancellationToken = default)
    {
        var criteria = new MovementQueryCriteria
        {
            WarehouseId = query.WarehouseId.HasValue && query.WarehouseId.Value != Guid.Empty
                ? WarehouseId.From(query.WarehouseId.Value) : null,
            BatchId = query.BatchId.HasValue && query.BatchId.Value != Guid.Empty
                ? BatchId.From(query.BatchId.Value) : null,
            ProductId = query.ProductId.HasValue && query.ProductId.Value != Guid.Empty
                ? query.ProductId.Value : null,
            MovementTypes = query.MovementTypes,
            DateFromUtc = query.DateFromUtc,
            DateToUtc = query.DateToUtc,
            Page = Page(query.Page),
            PageSize = Size(query.PageSize)
        };

        return await _stockMovementQueryRepository.GetPagedAsync(criteria, cancellationToken);
    }

    public async Task<ProductStockDistributionDto> GetProductStockAsync(GetProductStockQuery query, CancellationToken cancellationToken = default)
    {
        if (query.ProductId == Guid.Empty)
            throw new ArgumentException("Product ID cannot be empty.", nameof(query.ProductId));

        var rows = await _reportRepository.GetProductStockDistributionAsync(query.ProductId, cancellationToken);
        if (query.WarehouseId is { } wid && wid != Guid.Empty)
            rows = rows.Where(r => r.WarehouseId == wid).ToList();

        var total = await _reportRepository.GetProductTotalUnitsAsync(query.ProductId, cancellationToken);

        return new ProductStockDistributionDto(query.ProductId, total, rows.ToList());
    }

    public async Task<int> GetProductUnallocatedUnitsAsync(GetProductUnallocatedUnitsQuery query, CancellationToken cancellationToken = default)
    {
        if (query.ProductId == Guid.Empty)
            throw new ArgumentException("Product ID cannot be empty.", nameof(query.ProductId));

        return await _reportRepository.GetProductUnallocatedUnitsAsync(query.ProductId, cancellationToken);
    }

    public async Task<int> GetBatchQuantityInWarehouseAsync(GetBatchQuantityInWarehouseQuery query, CancellationToken cancellationToken = default)
        => await _warehouseBatchQueryRepository.GetQuantityInWarehouseAsync(
            WarehouseId.From(query.WarehouseId),
            BatchId.From(query.BatchId),
            cancellationToken);

    public async Task<int> GetWarehouseTotalUnitsAsync(GetWarehouseTotalUnitsQuery query, CancellationToken cancellationToken = default)
    {
        if (query.WarehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse ID cannot be empty.", nameof(query.WarehouseId));

        var placements = await _warehouseBatchQueryRepository.GetAllAsync(WarehouseId.From(query.WarehouseId), cancellationToken);
        return placements.Sum(p => p.Quantity);
    }

    #endregion
}
