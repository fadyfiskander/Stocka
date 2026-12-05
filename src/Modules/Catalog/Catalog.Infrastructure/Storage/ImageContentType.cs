using System.Text;

namespace Catalog.Infrastructure.Storage;

/// <summary>
/// Detects an image content type from its leading bytes (magic numbers, or markup for SVG),
/// because <c>IStorageServices</c> only receives a raw stream.
/// </summary>
public static class ImageContentType
{
    public const string Fallback = "application/octet-stream";

    /// <summary>Number of leading bytes needed by <see cref="Detect"/>. SVG needs more than the binary signatures.</summary>
    public const int HeaderLength = 512;

    public static string Detect(ReadOnlySpan<byte> header)
    {
        // JPEG: FF D8 FF
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return "image/jpeg";

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";

        // GIF: "GIF8"
        if (header.Length >= 4 && header[..4].SequenceEqual("GIF8"u8))
            return "image/gif";

        // WEBP: "RIFF" .... "WEBP"
        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
            return "image/webp";

        // SVG: markup that starts with '<' (after optional BOM/whitespace) and contains an <svg element
        var text = Encoding.UTF8.GetString(header);
        if (text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n').StartsWith('<')
            && text.Contains("<svg", StringComparison.OrdinalIgnoreCase))
            return "image/svg+xml";

        return Fallback;
    }
}
