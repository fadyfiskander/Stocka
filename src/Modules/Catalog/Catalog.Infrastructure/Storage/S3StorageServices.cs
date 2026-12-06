using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Catalog.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Catalog.Infrastructure.Storage;

/// <summary>
/// Product image storage backed by any S3-compatible object store (RustFS, MinIO, AWS S3).
/// The bucket stays private: images are never exposed through the storage endpoint.
/// They are streamed back to clients by the application (Catalog image endpoint),
/// so the internal address (e.g. http://rustfs:9000) never leaks to the browser.
/// Register as a singleton: it owns one S3 client and caches the "bucket ensured" state.
/// </summary>
internal sealed class S3StorageServices : IStorageServices, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly string _bucket;
    private readonly ILogger<S3StorageServices> _logger;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private volatile bool _bucketReady;

    public S3StorageServices(IOptions<S3StorageOptions> options, ILogger<S3StorageServices> logger)
    {
        var opts = options.Value;

        if (!opts.IsConfigured)
            throw new InvalidOperationException(
                "S3 storage is not configured. Set the Storage section (ServiceUrl, AccessKey, SecretKey, BucketName).");

        _bucket = opts.BucketName;
        _logger = logger;
        _client = CreateClient(opts);
    }

    // ───────────────────────── Public API ─────────────────────────

    /// <summary>
    /// Uploads (or replaces) the product image and returns its object key.
    /// The key is stable and storage-agnostic; clients read the image through the app endpoint, not a storage URL.
    /// </summary>
    public async Task<bool> UploadProductImageAsync(
        Guid organizationId,
        Guid productId,
        Stream imageFile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imageFile);

        await EnsureBucketAsync(cancellationToken);

        var key = BuildObjectKey(organizationId, productId);

        var (content, ownsContent) = await ToSeekableAsync(imageFile, cancellationToken);
        try
        {
            var contentType = await DetectContentTypeAsync(content, cancellationToken);

            await _client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = _bucket,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false
            }, cancellationToken);

            _logger.LogInformation(
                "Uploaded product image {ProductId} to {Bucket}/{Key} ({ContentType})",
                productId, _bucket, key, contentType);

            return true;
        }
        finally
        {
            if (ownsContent)
                await content.DisposeAsync();
        }
    }

    /// <summary>
    /// Opens the product image as a stream. The caller must dispose it.
    /// Throws <see cref="FileNotFoundException"/> when the image does not exist.
    /// </summary>
    public async Task<Stream?> GetProductImageAsync(
        Guid organizationId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var key = BuildObjectKey(organizationId, productId);

        try
        {
            var response = await _client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = _bucket,
                Key = key
            }, cancellationToken);

            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "NoSuchKey" or "NoSuchBucket"
                                           || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"Product image not found: {key}", key, ex);
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _bucketLock.Dispose();
    }

    // ───────────────────────── Client setup ─────────────────────────

    private static AmazonS3Client CreateClient(S3StorageOptions opts)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = opts.ServiceUrl,
            ForcePathStyle = opts.ForcePathStyle,

            // S3-compatible servers (RustFS/MinIO): the SDK v4 adds CRC32 checksums to every
            // request/response by default, which some of them reject. Only use them when required.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        return new AmazonS3Client(new BasicAWSCredentials(opts.AccessKey, opts.SecretKey), config);
    }

    // ───────────────────────── Object key ─────────────────────────

    /// <summary>{organizationId}/Products/{productId} (no dashes).</summary>
    private static string BuildObjectKey(Guid organizationId, Guid productId)
        => $"{organizationId:N}/Products/{productId:N}";

    // ───────────────────────── Upload helpers ─────────────────────────

    /// <summary>Content type is sniffed from the bytes; the stream position is restored afterwards.</summary>
    private static async Task<string> DetectContentTypeAsync(Stream seekable, CancellationToken ct)
    {
        var start = seekable.Position;
        var header = new byte[ImageContentType.HeaderLength];

        var read = await seekable.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        seekable.Position = start;

        return ImageContentType.Detect(header.AsSpan(0, read));
    }

    /// <summary>
    /// PutObject needs a seekable stream (length + position). If the caller's stream is
    /// forward-only (e.g. an IFormFile stream on some paths), it is buffered in memory.
    /// Product images are small, so this is acceptable.
    /// </summary>
    private static async Task<(Stream Stream, bool OwnsStream)> ToSeekableAsync(Stream source, CancellationToken ct)
    {
        if (source.CanSeek)
            return (source, false);

        var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        return (buffer, true);
    }

    // ───────────────────────── Bucket bootstrap ─────────────────────────

    private async Task EnsureBucketAsync(CancellationToken ct)
    {
        if (_bucketReady)
            return;

        await _bucketLock.WaitAsync(ct);
        try
        {
            if (_bucketReady)
                return;

            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_client, _bucket))
                await CreateBucketAsync(ct);

            _bucketReady = true;
        }
        finally
        {
            _bucketLock.Release();
        }
    }

    private async Task CreateBucketAsync(CancellationToken ct)
    {
        try
        {
            await _client.PutBucketAsync(new PutBucketRequest { BucketName = _bucket }, ct);
            _logger.LogInformation("Created storage bucket {Bucket}", _bucket);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
        {
            // Created concurrently by another instance; nothing to do.
        }
    }

    public async Task DeleteProductImageAsync(Guid organizationId, Guid productId, CancellationToken cancellationToken = default)
    {
        var key = BuildObjectKey(organizationId, productId);

        try
        {
            var response = await _client.DeleteObjectAsync(new DeleteObjectRequest
            {
                BucketName = _bucket,
                Key = key
            }, cancellationToken);
        }
        catch (AmazonS3Exception ex) when (ex.ErrorCode is "NoSuchKey" or "NoSuchBucket"
                                           || ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new FileNotFoundException($"Product image not found: {key}", key, ex);
        }
    }
}