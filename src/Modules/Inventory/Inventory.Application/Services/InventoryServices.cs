using BuildingBlocks.Application.Abstractions;
using Catalog.Contracts.Services;
using Inventory.Application.Repositories.Queries;
using Inventory.Contracts.DTOs;
using Inventory.Contracts.Requests;
using Inventory.Contracts.Services;
using Inventory.Contracts.UseCases.ReportCases;
using Inventory.Contracts.UseCases.StockCases;
using Inventory.Contracts.UseCases.WarehouseCases;
using MediatR;

namespace Inventory.Application.Services;

/// <summary>
/// Public cross-module adapter: the single entry point to the Inventory module.
/// Commands go through the MediatR pipeline (validation and unit-of-work included);
/// queries call the read repositories directly.
/// </summary>
public partial class InventoryServices : IInventoryServices
{
    private readonly IMediator _mediator;
    private readonly IWarehouseQueryRepository _warehouseQueryRepository;
    private readonly IBatchQueryRepository _batchQueryRepository;
    private readonly IWarehouseBatchQueryRepository _warehouseBatchQueryRepository;
    private readonly IStockMovementQueryRepository _stockMovementQueryRepository;
    private readonly IInventoryReportQueryRepository _reportRepository;
    private readonly ICatalogServices _catalogServices;
    private readonly ICurrentUserService _currentUser;

    public InventoryServices(
        IMediator mediator,
        IWarehouseQueryRepository warehouseQueryRepository,
        IBatchQueryRepository batchQueryRepository,
        IWarehouseBatchQueryRepository warehouseBatchQueryRepository,
        IStockMovementQueryRepository stockMovementQueryRepository,
        IInventoryReportQueryRepository reportRepository,
        ICatalogServices catalogServices,
        ICurrentUserService currentUser)
    {
        _mediator = mediator;
        _warehouseQueryRepository = warehouseQueryRepository;
        _batchQueryRepository = batchQueryRepository;
        _warehouseBatchQueryRepository = warehouseBatchQueryRepository;
        _stockMovementQueryRepository = stockMovementQueryRepository;
        _reportRepository = reportRepository;
        _catalogServices = catalogServices;
        _currentUser = currentUser;
    }

    private Guid OrganizationId =>
        _currentUser.OrganizationId
        ?? throw new InvalidOperationException("OrganizationId is missing from the current user context.");

    private static int Page(int page) => Math.Max(1, page);
    private static int Size(int pageSize) => Math.Clamp(pageSize, 1, 100);

    #region Cross-module reads

    public async Task<InventoryReport> GetInventoryReportAsync(InventoryReportRequest request, CancellationToken cancellationToken = default)
    {
        var summary = await GetInventorySummaryAsync(new InventorySummaryQuery(), cancellationToken);
        return new InventoryReport(
            summary.OrganizationId,
            summary.TotalWarehouses,
            summary.ActiveWarehouses,
            summary.TotalBatches,
            summary.ExhaustedBatches,
            summary.UnitsInWarehouses,
            summary.UnallocatedUnits,
            summary.TotalInventoryCost,
            summary.GeneratedAtUtc);
    }

    public async Task<StockAvailabilityResponse> GetStockAvailabilityAsync(StockAvailabilityRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ProductId == Guid.Empty)
            throw new ArgumentException("Product ID is required.", nameof(request.ProductId));

        var stock = await GetProductStockAsync(
            new GetProductStockQuery(request.ProductId, request.WarehouseId), cancellationToken);

        var unallocated = await GetProductUnallocatedUnitsAsync(
            new GetProductUnallocatedUnitsQuery(request.ProductId), cancellationToken);

        return new StockAvailabilityResponse(
            stock.ProductId,
            request.WarehouseId,
            stock.TotalQuantity,
            unallocated,
            stock.Distribution.Select(d => new StockAvailabilityRow(d.WarehouseId, d.Quantity)).ToList());
    }

    public async Task<IReadOnlyList<InventoryWarehouseDto>> GetActiveWarehousesAsync(CancellationToken cancellationToken = default)
    {
        var warehouses = await ListWarehousesAsync(new ListWarehousesQuery
        {
            IsActive = true,
            Page = 1,
            // Dictionary-style read: return the full active set (bounded by warehouse count per Organization).
            PageSize = 100
        }, cancellationToken);

        return warehouses.Items
            .Select(w => new InventoryWarehouseDto(w.Id, w.Name, w.Location, w.IsActive))
            .ToList();
    }

    #endregion
}
