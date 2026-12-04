using Catalog.Application.Common.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Catalog.Infrastructure.Services
{
    internal class StorageServices : IStorageServices
    {
        public StorageServices()
        {
            InitializeStorage();
        }

        private void InitializeStorage()
        {
            // Initialize storage service (e.g., Azure Blob Storage, AWS S3, etc.)
        }

        private string GetImagePath(Guid organizationId, Guid productId)
            => Path.Combine(organizationId.ToString(), "Products", productId.ToString());
        

        public Task<Stream> GetProductImageAsync(Guid organizationId, Guid productId, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }

        public Task<string> UploadProductImageAsync(Guid organizationId, Guid productId, Stream imageFile, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }
}