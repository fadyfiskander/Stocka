namespace Inventory.Application.Common.Interfaces
{
    /// <summary>
    /// Marker implemented by the Application-side request records that carry a pure
    /// contract record (declared in Inventory.Contracts) through the pipeline.
    /// ValidationBehavior uses it to run the contract's validators against the carried contract.
    /// </summary>
    public interface IContractRequest
    {
        /// <summary>The pure contract record being dispatched.</summary>
        object Contract { get; }
    }

    public interface IContractRequest<out TContract> : IContractRequest
        where TContract : notnull
    {
        /// <summary>The pure contract record being dispatched.</summary>
        new TContract Contract { get; }

        object IContractRequest.Contract => Contract;
    }
}
