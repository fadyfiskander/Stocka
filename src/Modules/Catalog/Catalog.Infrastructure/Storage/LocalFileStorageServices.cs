using Catalog.Application.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Catalog.Infrastructure.Storage;

/// <summary>
/// Development fallback used when no S3/RustFS endpoint is configured.
/// Stores product images on the local disk (under
/// <c>Storage:LocalRoot</c>, defaulting to the app base directory) and returns a
/// web-relative URL. Not suitable for multi-instance deployments.
/// </summary>
internal sealed class LocalFileStorageServices : IStorageServices
{
    private const string UploadsFolder = "uploads";

    private readonly string _rootPath;
    private readonly ILogger<LocalFileStorageServices> _logger;

    public LocalFileStorageServices(IConfiguration configuration, ILogger<LocalFileStorageServices> logger)
    {
        var configuredRoot = configuration["Storage:LocalRoot"];
        _rootPath = string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.Combine(AppContext.BaseDirectory, "wwwroot")
            : configuredRoot;

        _logger = logger;
    }

    public async Task<bool> UploadProductImageAsync(
        Guid organizationId,
        Guid productId,
        Stream imageFile,
        CancellationToken cancellationToken = default)
    {
        var relativePath = BuildRelativePath(organizationId, productId);
        var physicalPath = Path.Combine(_rootPath, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!);

        await using var target = File.Create(physicalPath);
        await imageFile.CopyToAsync(target, cancellationToken);

        _logger.LogInformation("Stored product image for product {ProductId} at {Path}", productId, physicalPath);

        return true;
    }

    public Task<Stream> GetProductImageAsync(
        Guid organizationId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var physicalPath = Path.Combine(_rootPath, BuildRelativePath(organizationId, productId));

        if (!File.Exists(physicalPath))
            throw new FileNotFoundException("Product image was not found.", physicalPath);

        Stream stream = File.OpenRead(physicalPath);
        return Task.FromResult(stream);
    }

    public Task DeleteProductImageAsync(
        Guid organizationId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var physicalPath = Path.Combine(_rootPath, BuildRelativePath(organizationId, productId));

        if (File.Exists(physicalPath))
            File.Delete(physicalPath);

        return Task.CompletedTask;
    }

    private static string BuildRelativePath(Guid organizationId, Guid productId)
        => Path.Combine(UploadsFolder, organizationId.ToString("N"), "Products", productId.ToString("N"));
}
