namespace McpOaiImage.Tools;

internal static class ImageFileHelper
{
    public static string ResolveFileExtension(string? outputFileFormat)
    {
        return (outputFileFormat?.Trim().ToLowerInvariant()) switch
        {
            "jpeg" or "jpg" => ".jpg",
            "webp" => ".webp",
            _ => ".png"
        };
    }

    public static string ResolveMimeType(string? outputFileFormat)
    {
        return (outputFileFormat?.Trim().ToLowerInvariant()) switch
        {
            "jpeg" or "jpg" => "image/jpeg",
            "webp" => "image/webp",
            _ => "image/png"
        };
    }
}
