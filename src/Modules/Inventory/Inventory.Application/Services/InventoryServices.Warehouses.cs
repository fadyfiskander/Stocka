using BuildingBlocks.Application.Common.Models;
using Inventory.Application.UseCases.WarehouseCases;
using Inventory.Contracts.DTOs.Warehouse;
using Inventory.Contracts.UseCases.WarehouseCases;
using Inventory.Domain.Warehouses;

namespace Inventory.Application.Services;

public partial class InventoryServices
{
    #region Warehouse commands (through the MediatR pipeline)

    public Task<WarehouseDto> ActivateWarehouseAsync(ActivateWarehouseCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new ActivateWarehouseRequest(command), cancellationToken);

    public Task<WarehouseDto> DeactivateWarehouseAsync(DeactivateWarehouseCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new DeactivateWarehouseRequest(command), cancellationToken);

    public Task<WarehouseDto> RegisterWarehouseAsync(RegisterWarehouseCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new RegisterWarehouseRequest(command), cancellationToken);

    public Task<WarehouseDto> UpdateWarehouseAsync(UpdateWarehouseCommand command, CancellationToken cancellationToken = default)
        => _mediator.Send(new UpdateWarehouseRequest(command), cancellationToken);

    #endregion

    #region Warehouse queries (direct repository access)

    public async Task<WarehouseDto> RetrieveWarehouseAsync(RetrieveWarehouseQuery query, CancellationToken cancellationToken = default)
    {
        if (query.WarehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse ID cannot be empty.", nameof(query.WarehouseId));

        var warehouse = await _warehouseQueryRepository.GetByIdAsync(WarehouseId.From(query.WarehouseId), cancellationToken);
        return warehouse ?? throw new KeyNotFoundException($"Warehouse '{query.WarehouseId}' was not found.");
    }

    public async Task<IEnumerable<WarehouseDto>> RetrieveWarehousesByNameAsync(RetrieveWarehousesByNameQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.Name))
            throw new ArgumentException("Warehouse name search value cannot be empty.", nameof(query.Name));

        return await _warehouseQueryRepository.GetByNameAsync(query.Name.Trim(), cancellationToken);
    }

    public async Task<PaginatedResult<WarehouseDto>> ListWarehousesAsync(ListWarehousesQuery query, CancellationToken cancellationToken = default)
    {
        var page = Page(query.Page);
        var pageSize = Size(query.PageSize);

        return query.IsActive.HasValue
            ? await _warehouseQueryRepository.GetPagedAsync(query.IsActive.Value, page, pageSize, cancellationToken)
            : await _warehouseQueryRepository.GetPagedAsync(page, pageSize, cancellationToken);
    }

    #endregion
}
