using Inventory.Contracts.DTOs.Batch;
using Inventory.Contracts.DTOs.StockMovement;
using Inventory.Contracts.DTOs.Warehouse;
using Inventory.Contracts.Services;
using Inventory.Contracts.UseCases.BatchCases;
using Inventory.Contracts.UseCases.StockCases;
using Inventory.Contracts.UseCases.WarehouseCases;
using Inventory.Domain.Warehouses;

namespace Inventory.Integration.Tests;

/// <summary>Shared command-driven setup for integration scenario tests, dispatched through the single Inventory contract.</summary>
internal static class TestOps
{
    public static async Task<(BatchDto Batch, WarehouseDto Warehouse)> CreateStockAsync(
        IInventoryServices inventory,
        string tag, int initialQuantity, int allocatedQuantity)
    {
        var warehouse = await inventory.RegisterWarehouseAsync(new RegisterWarehouseCommand
        {
            Name = "WH " + tag,
            Location = "Location " + tag,
            Type = (int)WarehouseType.Shop
        });

        var batch = await inventory.RegisterBatchAsync(new RegisterBatchCommand
        {
            ProductId = Guid.NewGuid(),
            PurchaseItemId = Guid.NewGuid(),
            InitialQuantity = initialQuantity,
            UnitCost = 10m
        });

        if (allocatedQuantity > 0)
        {
            await inventory.AllocateStockAsync(new AllocateStockCommand
            {
                BatchId = batch.Id,
                WarehouseId = warehouse.Id,
                Quantity = allocatedQuantity
            });
        }

        return (batch, warehouse);
    }

    public static Task<int> WarehouseQuantityAsync(IInventoryServices inventory, BatchDto batch, WarehouseDto warehouse) =>
        inventory.GetBatchQuantityInWarehouseAsync(new GetBatchQuantityInWarehouseQuery(batch.Id, warehouse.Id));

    public static async Task<List<StockMovementDto>> BatchHistoryAsync(IInventoryServices inventory, BatchDto batch) =>
        (await inventory.RetrieveBatchMovementHistoryAsync(new RetrieveBatchMovementHistoryQuery(batch.Id))).ToList();
}
