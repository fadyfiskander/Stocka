namespace Catalog.Infrastructure.Storage;

/// <summary>
/// S3-compatible object storage settings. Works with RustFS, MinIO, AWS S3,
/// and any other S3-compatible endpoint (the default here is RustFS).
/// </summary>
public sealed class S3StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Base URL of the S3 endpoint, e.g. http://rustfs:9000</summary>
    public string? ServiceUrl { get; set; }

    /// <summary>Access key (RustFS: RUSTFS_ACCESS_KEY).</summary>
    public string? AccessKey { get; set; }

    /// <summary>Secret key (RustFS: RUSTFS_SECRET_KEY).</summary>
    public string? SecretKey { get; set; }

    /// <summary>Bucket that holds product images.</summary>
    public string BucketName { get; set; } = "stocka";

    /// <summary>Region used for request signing; S3-compatible servers only need a value.</summary>
    public string Region { get; set; } = "us-east-1";

    /// <summary>RustFS/MinIO require path-style addressing (bucket in the path).</summary>
    public bool ForcePathStyle { get; set; } = true;

    /// <summary>
    /// When true (default), the app sets an anonymous read policy on the bucket
    /// so product images can be loaded directly by the browser. Disable it when
    /// the bucket must stay private (then serve images through the app instead).
    /// </summary>
    public bool PublicRead { get; set; } = true;

    /// <summary>
    /// Optional public base URL used to build browser-facing image URLs.
    /// When empty, <see cref="ServiceUrl"/> is used. Set this when the
    /// browser reaches storage through a different (external) address.
    /// </summary>
    public string? PublicBaseUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ServiceUrl) &&
        !string.IsNullOrWhiteSpace(AccessKey) &&
        !string.IsNullOrWhiteSpace(SecretKey);
}
