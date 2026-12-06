using System;
using System.Collections.Generic;
using System.Text;

namespace Catalog.Application.Common.Interfaces
{
    public interface IStorageServices
    {
        Task<bool> UploadProductImageAsync(Guid organizationId, Guid productId, Stream imageFile, CancellationToken cancellationToken = default);
        Task<Stream?> GetProductImageAsync(Guid organizationId, Guid productId, CancellationToken cancellationToken = default);
        Task DeleteProductImageAsync(Guid organizationId, Guid productId, CancellationToken cancellationToken = default);
    }
}
