namespace Catalog.Contracts.UseCases.ProductCases;

/// <summary>
/// Represents a partial update of an existing product: only provided (non-null)
/// fields change; unspecified fields keep their current values.
/// </summary>
/// <remarks>
/// At least one change must be requested (a field, a new image, or an image removal),
/// otherwise the request is rejected.
/// </remarks>
public record UpdateProductCommand
{
    /// <summary>The unique identifier of the product to update.</summary>
    public Guid ProductId { get; init; }

    /// <summary>New name; null keeps the current value.</summary>
    public string? Name { get; init; }

    /// <summary>New category identifier; null keeps the current value.</summary>
    public Guid? CategoryId { get; init; }

    /// <summary>New selling price; null keeps the current value.</summary>
    public decimal? SellingPrice { get; init; }

    /// <summary>New barcode; null keeps the current value.</summary>
    public string? Barcode { get; init; }

    /// <summary>
    /// Optional new image file. When provided it is uploaded to storage and
    /// replaces the current image.
    /// Cannot be bound from a form body, so the MVC layer sets it from the uploaded <c>IFormFile</c>.
    /// </summary>
    public Stream? ImageFile { get; init; }

    /// <summary>
    /// When true (and no <see cref="ImageFile"/> is provided) the current image is removed
    /// and the product falls back to the default placeholder.
    /// </summary>
    public bool RemoveImage { get; init; }
}