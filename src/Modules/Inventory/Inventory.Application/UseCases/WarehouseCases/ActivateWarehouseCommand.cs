using BuildingBlocks.Application.Abstractions;
using Inventory.Application.Common.Interfaces;
using Inventory.Application.Repositories.Commands;
using Inventory.Contracts.DTOs.Warehouse;
using Inventory.Contracts.UseCases.WarehouseCases;
using Inventory.Domain.Warehouses;
using MediatR;

namespace Inventory.Application.UseCases.WarehouseCases;

#region Handler
/// <summary>
/// Handles the activation of a warehouse and returns the updated warehouse data transfer object.
/// </summary>
public record ActivateWarehouseRequest(ActivateWarehouseCommand Contract)
    : ICommand<WarehouseDto>, IContractRequest<ActivateWarehouseCommand>;

public class ActivateWarehouseCommandHandler : IRequestHandler<ActivateWarehouseRequest, WarehouseDto>
{
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly ICurrentUserService _currentUser;

    public ActivateWarehouseCommandHandler(IWarehouseRepository warehouseRepository, ICurrentUserService currentUser)
    {
        _warehouseRepository = warehouseRepository;
        _currentUser = currentUser;
    }

    public async Task<WarehouseDto> Handle(ActivateWarehouseRequest request, CancellationToken cancellationToken)
    {
        var warehouse = await _warehouseRepository.GetByIdAsync(WarehouseId.From(request.Contract.WarehouseId))
            ?? throw new KeyNotFoundException($"Warehouse '{request.Contract.WarehouseId}' was not found.");

        var organizationId = _currentUser.OrganizationId;
        if (organizationId is null)
            throw new ArgumentNullException("OrganizationId is null, OrganizationId cannot be null");

        if (warehouse.OrganizationId != organizationId.Value)
            throw new KeyNotFoundException($"Warehouse '{request.Contract.WarehouseId}' was not found.");

        warehouse.Activate();
        await _warehouseRepository.UpdateAsync(warehouse);

        return new WarehouseDto(
            warehouse.Id.Value,
            warehouse.OrganizationId,
            warehouse.Name,
            warehouse.Location,
            warehouse.Description,
            warehouse.IsActive,
            (int)warehouse.Type);
    }
}
#endregion
