namespace McpOaiImage.Models;

public class ImageGenerationResult
{
    public byte[]? ImageBytes { get; set; }

    public string? RevisedPrompt { get; set; }
}
