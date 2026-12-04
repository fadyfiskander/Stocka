using BuildingBlocks.Application.Abstractions;
using Catalog.Contracts.Services;
using Inventory.Application.Common.Interfaces;
using Inventory.Application.Repositories.Commands;
using Inventory.Contracts.DTOs.Batch;
using Inventory.Contracts.UseCases.BatchCases;
using Inventory.Domain.Batches;
using MediatR;

namespace Inventory.Application.UseCases.BatchCases;

#region Handler
/// <summary>
/// Handles the registration: creates the batch entity through its constructor (which stamps the
/// current Organization) and returns the batch data transfer object. No stock placement happens here.
/// </summary>
public record RegisterBatchRequest(RegisterBatchCommand Contract)
    : ICommand<BatchDto>, IContractRequest<RegisterBatchCommand>;

public class RegisterBatchCommandHandler : IRequestHandler<RegisterBatchRequest, BatchDto>
{
    private readonly IBatchRepository _batchRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly ICatalogServices _catalogServices;

    public RegisterBatchCommandHandler(
        IBatchRepository batchRepository,
        ICurrentUserService currentUser,
        ICatalogServices catalogServices)
    {
        _batchRepository = batchRepository;
        _currentUser = currentUser;
        _catalogServices = catalogServices;
    }

    public async Task<BatchDto> Handle(RegisterBatchRequest request, CancellationToken cancellationToken)
    {
        var organizationId = _currentUser.OrganizationId;
        if (organizationId is null)
            throw new ArgumentNullException("OrganizationId is null, OrganizationId cannot be null");

        var batch = new Batch(
            request.Contract.PurchaseItemId,
            request.Contract.ProductId,
            organizationId.Value,
            request.Contract.InitialQuantity,
            request.Contract.UnitCost);

        await _batchRepository.AddAsync(batch);

        var product = await _catalogServices.RetrieveProductAsync(
            batch.ProductId,
            cancellationToken);

        return new BatchDto(
            batch.Id.Value,
            product.Name,
            batch.PurchaseItemId,
            batch.OrganizationId,
            batch.InitialQuantity,
            batch.RemainingQuantity,
            batch.UnitCost,
            batch.CreatedAt)
        {
            ProductId = batch.ProductId
        };
    }
}
#endregion
