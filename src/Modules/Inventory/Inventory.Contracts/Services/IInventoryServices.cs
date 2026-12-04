using BuildingBlocks.Application.Common.Models;
using Inventory.Contracts.DTOs;
using Inventory.Contracts.DTOs.Batch;
using Inventory.Contracts.DTOs.Reports;
using Inventory.Contracts.DTOs.Stock;
using Inventory.Contracts.DTOs.StockMovement;
using Inventory.Contracts.DTOs.Warehouse;
using Inventory.Contracts.Requests;
using Inventory.Contracts.UseCases.BatchCases;
using Inventory.Contracts.UseCases.ReportCases;
using Inventory.Contracts.UseCases.StockCases;
using Inventory.Contracts.UseCases.WarehouseCases;

namespace Inventory.Contracts.Services
{
    /// <summary>
    /// Public Inventory module contract: the single entry point for interacting with the module.
    /// Commands are dispatched through the application's MediatR pipeline (validation and
    /// unit-of-work behaviors); queries are served directly by the read repositories.
    /// Organization isolation is enforced by the application pipeline (tenant context),
    /// never by trusting caller-supplied IDs.
    /// </summary>
    public interface IInventoryServices
    {
        #region Cross-module reads
        /// <summary>Returns the organization-level inventory rollup for the current tenant context.</summary>
        Task<InventoryReport> GetInventoryReportAsync(InventoryReportRequest request, CancellationToken cancellationToken = default);

        /// <summary>Answers a product availability lookup for other modules (e.g., Sales checkout).</summary>
        Task<StockAvailabilityResponse> GetStockAvailabilityAsync(StockAvailabilityRequest request, CancellationToken cancellationToken = default);

        /// <summary>Returns the active warehouse dictionary (for destination pickers).</summary>
        Task<IReadOnlyList<InventoryWarehouseDto>> GetActiveWarehousesAsync(CancellationToken cancellationToken = default);
        #endregion

        #region Warehouse commands
        /// <summary>Activates an existing warehouse.</summary>
        Task<WarehouseDto> ActivateWarehouseAsync(ActivateWarehouseCommand command, CancellationToken cancellationToken = default);

        /// <summary>Deactivates an existing warehouse (non-destructive; stock and history are kept).</summary>
        Task<WarehouseDto> DeactivateWarehouseAsync(DeactivateWarehouseCommand command, CancellationToken cancellationToken = default);

        /// <summary>Registers a new warehouse for the current Organization.</summary>
        Task<WarehouseDto> RegisterWarehouseAsync(RegisterWarehouseCommand command, CancellationToken cancellationToken = default);

        /// <summary>Applies a partial metadata update; only provided fields change.</summary>
        Task<WarehouseDto> UpdateWarehouseAsync(UpdateWarehouseCommand command, CancellationToken cancellationToken = default);
        #endregion

        #region Warehouse queries
        /// <summary>Retrieves one warehouse by ID (cross-Organization IDs are indistinguishable from not-found).</summary>
        Task<WarehouseDto> RetrieveWarehouseAsync(RetrieveWarehouseQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves warehouses whose name contains the search value.</summary>
        Task<IEnumerable<WarehouseDto>> RetrieveWarehousesByNameAsync(RetrieveWarehousesByNameQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves a paged warehouse listing, optionally filtered by activation state.</summary>
        Task<PaginatedResult<WarehouseDto>> ListWarehousesAsync(ListWarehousesQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Stock commands
        /// <summary>Applies a physical-count correction to one warehouse/batch placement.</summary>
        Task<AdjustmentResultDto> AdjustStockAsync(AdjustStockCommand command, CancellationToken cancellationToken = default);

        /// <summary>Places a batch's unallocated units into a warehouse.</summary>
        Task<AllocateStockResultDto> AllocateStockAsync(AllocateStockCommand command, CancellationToken cancellationToken = default);

        /// <summary>Moves units of a batch between two warehouses as one transfer pair.</summary>
        Task<TransferStockResultDto> TransferStockAsync(TransferStockCommand command, CancellationToken cancellationToken = default);

        /// <summary>Writes damaged stock off a warehouse with a required reason.</summary>
        Task<StockMovementDto> WriteOffDamagedStockAsync(WriteOffDamagedStockCommand command, CancellationToken cancellationToken = default);

        /// <summary>Reverses a previously recorded movement by appending the opposite correction.</summary>
        Task<StockMovementDto> ReverseStockMovementAsync(ReverseStockMovementCommand command, CancellationToken cancellationToken = default);

        /// <summary>Issues stock out of a warehouse against a sale/order.</summary>
        Task<StockMovementDto> RecordSaleOutAsync(RecordSaleOutCommand command, CancellationToken cancellationToken = default);

        /// <summary>Records a customer return into the same batch/warehouse it was sold from.</summary>
        Task<StockMovementDto> RecordCustomerReturnAsync(RecordCustomerReturnCommand command, CancellationToken cancellationToken = default);
        #endregion

        #region Stock queries
        /// <summary>Retrieves a paged movement history with optional filters.</summary>
        Task<PaginatedResult<StockMovementDto>> ListMovementsAsync(ListMovementsQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves a product's organization-wide stock total and per-warehouse distribution.</summary>
        Task<ProductStockDistributionDto> GetProductStockAsync(GetProductStockQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the units of one product still unallocated across all its batches.</summary>
        Task<int> GetProductUnallocatedUnitsAsync(GetProductUnallocatedUnitsQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the current quantity held by one batch in one warehouse.</summary>
        Task<int> GetBatchQuantityInWarehouseAsync(GetBatchQuantityInWarehouseQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the raw total units currently held in one warehouse (see query caveats).</summary>
        Task<int> GetWarehouseTotalUnitsAsync(GetWarehouseTotalUnitsQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Batch commands
        /// <summary>Registers a batch received from a purchasing document (a receipt only — no placement).</summary>
        Task<BatchDto> RegisterBatchAsync(RegisterBatchCommand command, CancellationToken cancellationToken = default);
        #endregion

        #region Batch queries
        /// <summary>Retrieves full batch details preserving every quantity distinction.</summary>
        Task<BatchDetailsDto> RetrieveBatchAsync(RetrieveBatchQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves a paged batch listing with optional product/purchase-item/warehouse filters.</summary>
        Task<PaginatedResult<BatchDto>> ListBatchesAsync(ListBatchesQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves batches whose units have not yet been allocated to any warehouse.</summary>
        Task<PaginatedResult<BatchDto>> ListUnallocatedBatchesAsync(ListUnallocatedBatchesQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the complete chronological movement history of one batch (its audit trail).</summary>
        Task<IEnumerable<StockMovementDto>> RetrieveBatchMovementHistoryAsync(RetrieveBatchMovementHistoryQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Warehouse reports
        /// <summary>Retrieves a per-warehouse stock rollup.</summary>
        Task<IEnumerable<WarehouseStockSummaryDto>> GetWarehouseStockSummaryAsync(WarehouseStockSummaryQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves warehouses ranked by current units, paginated.</summary>
        Task<PaginatedResult<WarehouseStockSummaryDto>> GetWarehousesRankedByStockAsync(WarehousesRankedByStockQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves warehouses ranked by total stock cost, paginated.</summary>
        Task<PaginatedResult<WarehouseStockSummaryDto>> GetWarehousesRankedByCostAsync(WarehousesRankedByCostQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves per-batch stock detail inside one warehouse, paginated.</summary>
        Task<PaginatedResult<WarehouseInventoryItemDto>> GetWarehouseInventoryAsync(WarehouseInventoryQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves warehouses currently holding zero units.</summary>
        Task<IEnumerable<WarehouseStockSummaryDto>> GetZeroStockWarehousesAsync(ZeroStockWarehousesQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves inactive warehouses that still hold stock (control report).</summary>
        Task<IEnumerable<WarehouseStockSummaryDto>> GetInactiveWarehousesWithStockAsync(InactiveWarehousesWithStockQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Stock quantity reports
        /// <summary>Retrieves products whose total units across the organization's warehouses are zero, paginated.</summary>
        Task<PaginatedResult<ZeroStockProductDto>> GetZeroStockProductsAsync(ZeroStockProductsQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves batches with no units left to allocate (RemainingQuantity = 0).</summary>
        Task<IEnumerable<BatchDto>> GetBatchesWithZeroRemainingAsync(BatchesWithZeroRemainingQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Movement reports
        /// <summary>Retrieves movement counts/quantities grouped by type within an optional date window.</summary>
        Task<IEnumerable<MovementTypeTotalsDto>> GetMovementTypeTotalsAsync(MovementTypeTotalsQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves inbound vs outbound totals across a required date window.</summary>
        Task<InboundOutboundSummaryDto> GetInboundOutboundTotalsAsync(InboundOutboundTotalsQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the paged transfer pair history within an optional date window.</summary>
        Task<PaginatedResult<TransferHistoryDto>> GetTransferHistoryAsync(TransferHistoryQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the paged adjustment movement history within an optional date window.</summary>
        Task<PaginatedResult<StockMovementDto>> GetAdjustmentHistoryAsync(AdjustmentHistoryQuery query, CancellationToken cancellationToken = default);

        /// <summary>Retrieves the stock balance reconstructed from movement history as of a date.</summary>
        Task<PaginatedResult<HistoricalBalanceDto>> GetHistoricalBalanceAsync(HistoricalBalanceQuery query, CancellationToken cancellationToken = default);
        #endregion

        #region Summary
        /// <summary>Retrieves the organization-level scalar rollup backing the public Inventory report contract.</summary>
        Task<InventorySummaryDto> GetInventorySummaryAsync(InventorySummaryQuery query, CancellationToken cancellationToken = default);
        #endregion
    }
}
