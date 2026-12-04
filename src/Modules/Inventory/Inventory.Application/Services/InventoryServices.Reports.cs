using BuildingBlocks.Application.Common.Models;
using Inventory.Contracts.DTOs.Batch;
using Inventory.Contracts.DTOs.Reports;
using Inventory.Contracts.DTOs.StockMovement;
using Inventory.Contracts.UseCases.ReportCases;

namespace Inventory.Application.Services;

public partial class InventoryServices
{
    #region Warehouse reports

    public async Task<IEnumerable<WarehouseStockSummaryDto>> GetWarehouseStockSummaryAsync(WarehouseStockSummaryQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetWarehouseStockSummaryAsync(cancellationToken);

    public async Task<PaginatedResult<WarehouseStockSummaryDto>> GetWarehousesRankedByStockAsync(WarehousesRankedByStockQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetWarehousesRankedByStockAsync(query.Descending, Page(query.Page), Size(query.PageSize));

    public async Task<PaginatedResult<WarehouseStockSummaryDto>> GetWarehousesRankedByCostAsync(WarehousesRankedByCostQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetWarehousesRankedByCostAsync(query.Descending, Page(query.Page), Size(query.PageSize));

    public async Task<PaginatedResult<WarehouseInventoryItemDto>> GetWarehouseInventoryAsync(WarehouseInventoryQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetWarehouseInventoryAsync(query.WarehouseId, Page(query.Page), Size(query.PageSize));

    public async Task<IEnumerable<WarehouseStockSummaryDto>> GetZeroStockWarehousesAsync(ZeroStockWarehousesQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetZeroStockWarehousesAsync(cancellationToken);

    public async Task<IEnumerable<WarehouseStockSummaryDto>> GetInactiveWarehousesWithStockAsync(InactiveWarehousesWithStockQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetInactiveWarehousesWithStockAsync(cancellationToken);

    #endregion

    #region Stock quantity reports

    public async Task<PaginatedResult<ZeroStockProductDto>> GetZeroStockProductsAsync(ZeroStockProductsQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetZeroStockProductsAsync(Page(query.Page), Size(query.PageSize));

    public async Task<IEnumerable<BatchDto>> GetBatchesWithZeroRemainingAsync(BatchesWithZeroRemainingQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetBatchesWithZeroRemainingAsync(cancellationToken);

    #endregion

    #region Movement reports

    public async Task<IEnumerable<MovementTypeTotalsDto>> GetMovementTypeTotalsAsync(MovementTypeTotalsQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetMovementTotalsByTypeAsync(query.DateFromUtc, query.DateToUtc);

    public async Task<InboundOutboundSummaryDto> GetInboundOutboundTotalsAsync(InboundOutboundTotalsQuery query, CancellationToken cancellationToken = default)
    {
        if (query.DateFromUtc > query.DateToUtc)
            throw new ArgumentException("Date range is invalid: start must not be after end.", nameof(query));

        return await _reportRepository.GetInboundOutboundTotalsAsync(query.DateFromUtc, query.DateToUtc);
    }

    public async Task<PaginatedResult<TransferHistoryDto>> GetTransferHistoryAsync(TransferHistoryQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetTransferHistoryAsync(Page(query.Page), Size(query.PageSize), query.DateFromUtc, query.DateToUtc);

    public async Task<PaginatedResult<StockMovementDto>> GetAdjustmentHistoryAsync(AdjustmentHistoryQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetAdjustmentHistoryAsync(Page(query.Page), Size(query.PageSize), query.DateFromUtc, query.DateToUtc);

    public async Task<PaginatedResult<HistoricalBalanceDto>> GetHistoricalBalanceAsync(HistoricalBalanceQuery query, CancellationToken cancellationToken = default)
        => await _reportRepository.GetHistoricalBalanceAsync(query.AsOfUtc, Page(query.Page), Size(query.PageSize));

    #endregion

    #region Summary

    public async Task<InventorySummaryDto> GetInventorySummaryAsync(InventorySummaryQuery query, CancellationToken cancellationToken = default)
    {
        var totalWarehouses = await _reportRepository.GetWarehouseCountAsync(cancellationToken);
        var activeWarehouses = await _reportRepository.GetActiveWarehouseCountAsync(cancellationToken);
        var totalBatches = await _reportRepository.GetBatchCountAsync(cancellationToken);
        var exhaustedBatches = await _reportRepository.GetExhaustedBatchCountAsync(cancellationToken);
        var unitsInWarehouses = await _reportRepository.GetTotalUnitsInWarehousesAsync(cancellationToken);
        var unallocatedUnits = await _reportRepository.GetTotalUnallocatedUnitsAsync(cancellationToken);
        var totalCost = await _reportRepository.GetTotalInventoryCostAsync(cancellationToken);

        return new InventorySummaryDto(
            OrganizationId, totalWarehouses, activeWarehouses, totalBatches, exhaustedBatches,
            unitsInWarehouses, unallocatedUnits, totalCost, DateTime.UtcNow);
    }

    #endregion
}
