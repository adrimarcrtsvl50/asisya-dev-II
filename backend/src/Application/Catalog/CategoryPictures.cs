using System.Text;

namespace Asisya.Application.Catalog;

public static class CategoryPictures
{
    public static (byte[] Bytes, string ContentType) For(string name)
    {
        var svg = name.Trim().ToUpperInvariant() switch
        {
            "SERVIDORES" => """
                <svg xmlns="http://www.w3.org/2000/svg" width="640" height="400" viewBox="0 0 640 400">
                  <rect width="640" height="400" fill="#1c2430"/>
                  <rect x="170" y="70" width="300" height="220" rx="16" fill="#121820" stroke="#c9854a" stroke-width="4"/>
                  <rect x="198" y="98" width="244" height="36" rx="6" fill="#243044"/>
                  <rect x="198" y="148" width="244" height="36" rx="6" fill="#243044"/>
                  <rect x="198" y="198" width="244" height="36" rx="6" fill="#243044"/>
                  <text x="320" y="340" text-anchor="middle" fill="#f4f1ea" font-size="28" font-family="Georgia">SERVIDORES</text>
                </svg>
                """,
            "CLOUD" => """
                <svg xmlns="http://www.w3.org/2000/svg" width="640" height="400" viewBox="0 0 640 400">
                  <rect width="640" height="400" fill="#12343a"/>
                  <path d="M176 236c-30 0-52-22-52-50 0-26 18-46 44-50 8-38 42-64 82-64 30 0 56 16 70 38 10-8 22-12 34-12 32 0 56 22 62 50 32 2 56 28 56 60 0 34-28 60-62 60H176z" fill="#f4f1ea"/>
                  <text x="320" y="340" text-anchor="middle" fill="#f4f1ea" font-size="28" font-family="Georgia">CLOUD</text>
                </svg>
                """,
            _ => """
                <svg xmlns="http://www.w3.org/2000/svg" width="640" height="400" viewBox="0 0 640 400">
                  <rect width="640" height="400" fill="#efe6d6"/>
                  <rect x="180" y="100" width="280" height="170" rx="20" fill="#1c2430"/>
                  <text x="320" y="340" text-anchor="middle" fill="#1c2430" font-size="28" font-family="Georgia">CATEGORIA</text>
                </svg>
                """
        };

        return (Encoding.UTF8.GetBytes(svg), "image/svg+xml");
    }

    public static string ToDataUri(byte[]? bytes, string? contentType)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return string.Empty;
        }

        var type = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;
        return $"data:{type};base64,{Convert.ToBase64String(bytes)}";
    }
}
