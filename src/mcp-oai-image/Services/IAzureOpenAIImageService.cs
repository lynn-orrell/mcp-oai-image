using McpOaiImage.Models;

namespace McpOaiImage.Services;

public interface IAzureOpenAIImageService
{
    Task<List<ImageGenerationResult>> GenerateImageAsync(
        string prompt,
        string? size = null,
        string? quality = null,
        string? outputFileFormat = null,
        int? outputCompression = null,
        string? background = null,
        string? moderation = null,
        int n = 1,
        CancellationToken cancellationToken = default);

    Task<List<ImageGenerationResult>> EditImageAsync(
        string prompt,
        byte[] imageBytes,
        byte[]? maskBytes = null,
        List<byte[]>? additionalImages = null,
        string? size = null,
        string? quality = null,
        string? inputFidelity = null,
        string? outputFileFormat = null,
        int? outputCompression = null,
        string? background = null,
        CancellationToken cancellationToken = default);
}
