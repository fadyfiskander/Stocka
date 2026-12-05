using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Catalog.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Catalog.Infrastructure.Storage;

/// <summary>
/// Product image storage backed by any S3-compatible object store.
/// In Docker this points at RustFS; locally it can point at RustFS, MinIO, or AWS S3.
/// </summary>
internal sealed class S3StorageServices : IStorageServices
{
    // Object content type used for product images. The IStorageServices contract
    // carries a raw stream only, so the content type cannot be supplied per-call.
    private const string DefaultContentType = "application/octet-stream";

    private readonly AmazonS3Client _client;
    private readonly S3StorageOptions _options;
    private readonly ILogger<S3StorageServices> _logger;
    private readonly SemaphoreSlim _ensureLock = new(1, 1);
    private bool _bucketEnsured;

    public S3StorageServices(IOptions<S3StorageOptions> options, ILogger<S3StorageServices> logger)
    {
        _options = options.Value;
        _logger = logger;

        if (!_options.IsConfigured)
            throw new InvalidOperationException(
                "S3 storage is not configured. Set the Storage section (ServiceUrl, AccessKey, SecretKey, BucketName).");

        var config = new AmazonS3Config
        {
            ServiceURL = _options.ServiceUrl,
            ForcePathStyle = _options.ForcePathStyle
        };

        _client = new AmazonS3Client(
            new BasicAWSCredentials(_options.AccessKey, _options.SecretKey),
            config);
    }

    /// <summary>
    /// Uploads a product image to the S3-compatible object store, ensuring the bucket exists and is configured for public read access if requested.
    /// </summary>
    /// <param name="organizationId"></param>
    /// <param name="productId"></param>
    /// <param name="imageFile"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<string> UploadProductImageAsync(
        Guid organizationId,
        Guid productId,
        Stream imageFile,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketAsync(cancellationToken);

        var key = BuildObjectKey(organizationId, productId);

        if(imageFile is null)
        {
            _logger.LogInformation("No product image provided for product {ProductId}; skipping upload.", productId);
            return BuildPublicUrl(key);
        }

        var request = new PutObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key,
            InputStream = imageFile,
            ContentType = DefaultContentType,
            AutoCloseStream = false,
            // RustFS/MinIO compatibility: avoid SigV4 streaming payload signing and
            // the SDK v4 default trailing CRC32 checksum, which some S3-compatible
            // servers reject.
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true
        };

        await _client.PutObjectAsync(request, cancellationToken);
        _logger.LogInformation("Uploaded product image for product {ProductId} to {Bucket}/{Key}", productId, _options.BucketName, key);

        return BuildPublicUrl(key);
    }

    /// <summary>
    /// Retrieves a product image from the S3-compatible object store as a stream. The caller is responsible for disposing the stream.
    /// </summary>
    /// <param name="organizationId"></param>
    /// <param name="productId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<Stream> GetProductImageAsync(
        Guid organizationId,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var key = BuildObjectKey(organizationId, productId);

        var response = await _client.GetObjectAsync(new GetObjectRequest
        {
            BucketName = _options.BucketName,
            Key = key
        }, cancellationToken);

        return response.ResponseStream;
    }

    /// <summary>
    /// Same object naming used by the original placeholder: {organizationId}/Products/{productId}.
    /// </summary>
    private static string BuildObjectKey(Guid organizationId, Guid productId)
        => $"{organizationId:N}/Products/{productId:N}";

    private string BuildPublicUrl(string key)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
            ? _options.ServiceUrl
            : _options.PublicBaseUrl;

        return $"{baseUrl!.TrimEnd('/')}/{_options.BucketName}/{key}";
    }

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        if (_bucketEnsured)
            return;

        await _ensureLock.WaitAsync(cancellationToken);
        try
        {
            if (_bucketEnsured)
                return;

            try
            {
                await _client.GetBucketLocationAsync(new GetBucketLocationRequest
                {
                    BucketName = _options.BucketName
                }, cancellationToken);
            }
            catch (AmazonS3Exception)
            {
                // S3-compatible servers (RustFS/MinIO) vary in how they report a
                // missing bucket. Attempt to create it; "already exists" is fine.
                try
                {
                    await _client.PutBucketAsync(new PutBucketRequest
                    {
                        BucketName = _options.BucketName
                    }, cancellationToken);
                    _logger.LogInformation("Created storage bucket {Bucket}", _options.BucketName);
                }
                catch (AmazonS3Exception createEx) when (
                    createEx.ErrorCode is "BucketAlreadyOwnedByYou" or "BucketAlreadyExists")
                {
                    // Bucket is there; nothing to do.
                }
            }

            if (_options.PublicRead)
            {
                await ApplyPublicReadPolicyAsync(cancellationToken);
            }

            _bucketEnsured = true;
        }
        finally
        {
            _ensureLock.Release();
        }
    }

    private async Task ApplyPublicReadPolicyAsync(CancellationToken cancellationToken)
    {
        var policy = $$"""
        {
          "Version": "2012-10-17",
          "Statement": [
            {
              "Sid": "PublicReadGetObject",
              "Effect": "Allow",
              "Principal": { "AWS": ["*"] },
              "Action": ["s3:GetObject"],
              "Resource": ["arn:aws:s3:::{{_options.BucketName}}/*"]
            }
          ]
        }
        """;

        try
        {
            await _client.PutBucketPolicyAsync(new PutBucketPolicyRequest
            {
                BucketName = _options.BucketName,
                Policy = policy
            }, cancellationToken);
        }
        catch (AmazonS3Exception ex)
        {
            _logger.LogWarning(ex, "Could not set public-read policy on bucket {Bucket}; images may require credentials.", _options.BucketName);
        }
    }
}
