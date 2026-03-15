using McpOaiImage.Services;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace McpOaiImage.Tools;

[McpServerToolType]
public class GenerateImageTool
{
    private readonly IAzureOpenAIImageService _service;

    public GenerateImageTool(IAzureOpenAIImageService service)
    {
        _service = service;
    }

    [McpServerTool, Description("Generates an image from a text prompt using Azure OpenAI Image 1.5")]
    public async Task<IEnumerable<ContentBlock>> GenerateImage(
        [Description("Text description of the image to generate")] string prompt,
        [Description("Image dimensions: 1024x1024, 1024x1536, 1536x1024, or auto. Defaults to auto")] string? size = null,
        [Description("Image quality: low, medium, high, or auto. Defaults to auto")] string? quality = null,
        [Description("Output file format: png, jpeg, or webp. Defaults to png")] string? outputFileFormat = null,
        [Description("Compression level for jpeg/webp output (0-100). Lower values = smaller file. Ignored for png")] int? outputCompression = null,
        [Description("Background mode: transparent, opaque, or auto. Use transparent for images with alpha channel. Defaults to auto")] string? background = null,
        [Description("Content moderation level: auto or low. Defaults to auto")] string? moderation = null,
        [Description("Number of images to generate (1-10). Defaults to 1")] int n = 1,
        [Description("Optional directory path to save generated images. Files are auto-named image_1.png, image_2.png, etc. Directory is created if it doesn't exist.")] string? outputPath = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return CreateTextResponse("Image generation failed: prompt is required.");
            }

            if (n is < 1 or > 10)
            {
                return CreateTextResponse("Image generation failed: n must be between 1 and 10.");
            }

            string mimeType = ImageFileHelper.ResolveMimeType(outputFileFormat);
            string fileExtension = ImageFileHelper.ResolveFileExtension(outputFileFormat);

            var results = await _service.GenerateImageAsync(prompt, size, quality, outputFileFormat, outputCompression, background, moderation, n).ConfigureAwait(false);
            List<ContentBlock> blocks = [];

            for (int i = 0; i < results.Count; i++)
            {
                var result = results[i];
                int imageNumber = i + 1;

                if (!string.IsNullOrWhiteSpace(result.RevisedPrompt))
                {
                    blocks.Add(new TextContentBlock { Text = $"Image {imageNumber} revised prompt: {result.RevisedPrompt}" });
                }

                if (result.ImageBytes is { Length: > 0 } imageBytes)
                {
                    blocks.Add(ImageContentBlock.FromBytes(imageBytes, mimeType));

                    if (!string.IsNullOrWhiteSpace(outputPath))
                    {
                        try
                        {
                            string normalizedOutputPath = Path.GetFullPath(outputPath);
                            Directory.CreateDirectory(normalizedOutputPath);

                            string fullPath = Path.Combine(normalizedOutputPath, $"image_{imageNumber}{fileExtension}");

                            if (File.Exists(fullPath))
                            {
                                string guidSegment = Guid.NewGuid().ToString("N")[..8];
                                fullPath = Path.Combine(normalizedOutputPath, $"image_{imageNumber}_{guidSegment}{fileExtension}");
                            }

                            File.WriteAllBytes(fullPath, imageBytes);
                            blocks.Add(new TextContentBlock { Text = $"Image {imageNumber} saved to: {fullPath}" });
                        }
                        catch (Exception ex)
                        {
                            blocks.Add(new TextContentBlock { Text = $"Warning: Image {imageNumber} could not be saved to disk: {ex.Message}" });
                        }
                    }
                }
            }

            if (blocks.Count == 0)
            {
                blocks.Add(new TextContentBlock { Text = "Image generation completed, but no image content was returned." });
            }

            return blocks;
        }
        catch (Exception ex)
        {
            return CreateTextResponse($"Image generation failed: {ex.Message}");
        }
    }

    private static IEnumerable<ContentBlock> CreateTextResponse(string message)
    {
        return [new TextContentBlock { Text = message }];
    }
}
