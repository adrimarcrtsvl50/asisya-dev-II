using System.Text;

namespace Asisya.Application.Catalog;

/// <summary>Comprueba que una foto subida sea de un tipo permitido y que su contenido corresponda a ese tipo.</summary>
public static class PictureInspector
{
    public const string Svg = "image/svg+xml";

    private const int SvgProbeLength = 2048;

    public static IReadOnlyCollection<string> AllowedContentTypes { get; } =
        ["image/png", "image/jpeg", "image/gif", "image/webp", Svg];

    public static bool IsAllowedContentType(string? contentType) =>
        contentType is not null && AllowedContentTypes.Contains(contentType.Trim(), StringComparer.OrdinalIgnoreCase);

    public static bool MatchesContent(ReadOnlySpan<byte> content, string? contentType)
    {
        if (contentType is null || content.IsEmpty)
        {
            return false;
        }

        return contentType.Trim().ToUpperInvariant() switch
        {
            "IMAGE/PNG" => content.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
            "IMAGE/JPEG" => content.StartsWith<byte>([0xFF, 0xD8, 0xFF]),
            "IMAGE/GIF" => content.StartsWith("GIF87a"u8) || content.StartsWith("GIF89a"u8),
            "IMAGE/WEBP" => content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content.Slice(8, 4).SequenceEqual("WEBP"u8),
            "IMAGE/SVG+XML" => LooksLikeSvg(content),
            _ => false
        };
    }

    private static bool LooksLikeSvg(ReadOnlySpan<byte> content)
    {
        var probe = content.Length > SvgProbeLength ? content[..SvgProbeLength] : content;
        return Encoding.UTF8.GetString(probe).Contains("<svg", StringComparison.OrdinalIgnoreCase);
    }
}
