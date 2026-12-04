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
/// Creates the warehouse through the domain factory (which enforces name and type invariants)
/// and returns the created warehouse data transfer object.
/// </summary>
public record RegisterWarehouseRequest(RegisterWarehouseCommand Contract)
    : ICommand<WarehouseDto>, IContractRequest<RegisterWarehouseCommand>;

public class RegisterWarehouseCommandHandler : IRequestHandler<RegisterWarehouseRequest, WarehouseDto>
{
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly ICurrentUserService _currentUser;

    public RegisterWarehouseCommandHandler(IWarehouseRepository warehouseRepository, ICurrentUserService currentUser)
    {
        _warehouseRepository = warehouseRepository;
        _currentUser = currentUser;
    }

    public async Task<WarehouseDto> Handle(RegisterWarehouseRequest request, CancellationToken cancellationToken)
    {
        var organizationId = _currentUser.OrganizationId;
        if (organizationId is null)
            throw new ArgumentNullException("OrganizationId is null, OrganizationId cannot be null");

        var warehouse = Warehouse.Create(
            organizationId.Value,
            request.Contract.Name,
            (WarehouseType)request.Contract.Type,
            request.Contract.Location,
            request.Contract.Description);

        await _warehouseRepository.AddAsync(warehouse);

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
