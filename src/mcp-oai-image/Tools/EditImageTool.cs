using McpOaiImage.Models;
using McpOaiImage.Services;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace McpOaiImage.Tools;

[McpServerToolType]
public class EditImageTool
{
    private readonly IAzureOpenAIImageService _service;

    public EditImageTool(IAzureOpenAIImageService service) => _service = service;

    [McpServerTool, Description("Edits an image using a text prompt and optional mask for inpainting via Azure OpenAI Image 1.5")]
    public async Task<IEnumerable<ContentBlock>> EditImage(
        [Description("Text description of the desired edit")] string prompt,
        [Description("Absolute file path to the source image to edit")] string imagePath,
        [Description("Absolute file path to the mask image (white areas will be edited, black areas preserved). Optional.")] string? maskPath = null,
        [Description("Output dimensions: 1024x1024, 1024x1536, 1536x1024, or auto")] string? size = null,
        [Description("Image quality: low, medium, high, or auto")] string? quality = null,
        [Description("Fidelity to the input image: low or high")] string? inputFidelity = null,
        [Description("Output file format: png, jpeg, or webp. Defaults to png")] string? outputFileFormat = null,
        [Description("Compression level for jpeg/webp output (0-100). Lower values = smaller file. Ignored for png")] int? outputCompression = null,
        [Description("Background mode: transparent, opaque, or auto. Use transparent for images with alpha channel. Defaults to auto")] string? background = null,
        [Description("Optional directory path to save the edited image. File is auto-named image_1.png, etc. Directory is created if it doesn't exist.")] string? outputPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(imagePath))
        {
            return
            [
                new TextContentBlock { Text = $"Source image file was not found: {imagePath}" }
            ];
        }

        if (!string.IsNullOrWhiteSpace(maskPath) && !File.Exists(maskPath))
        {
            return
            [
                new TextContentBlock { Text = $"Mask image file was not found: {maskPath}" }
            ];
        }

        string mimeType = ImageFileHelper.ResolveMimeType(outputFileFormat);
        string fileExtension = ImageFileHelper.ResolveFileExtension(outputFileFormat);

        try
        {
            byte[] imageBytes = await File.ReadAllBytesAsync(imagePath, cancellationToken).ConfigureAwait(false);
            byte[]? maskBytes = string.IsNullOrWhiteSpace(maskPath)
                ? null
                : await File.ReadAllBytesAsync(maskPath, cancellationToken).ConfigureAwait(false);

            List<ImageGenerationResult> results = await _service.EditImageAsync(
                prompt,
                imageBytes,
                maskBytes,
                size,
                quality,
                inputFidelity,
                outputFileFormat,
                outputCompression,
                background,
                cancellationToken).ConfigureAwait(false);

            List<ContentBlock> contentBlocks = [];
            int imageNumber = 1;

            foreach (ImageGenerationResult result in results)
            {
                if (!string.IsNullOrWhiteSpace(result.RevisedPrompt))
                {
                    contentBlocks.Add(new TextContentBlock { Text = $"Image {imageNumber} revised prompt: {result.RevisedPrompt}" });
                }

                if (result.ImageBytes is { Length: > 0 } editedImageBytes)
                {
                    contentBlocks.Add(ImageContentBlock.FromBytes(editedImageBytes, mimeType));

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

                            File.WriteAllBytes(fullPath, editedImageBytes);
                            contentBlocks.Add(new TextContentBlock { Text = $"Image {imageNumber} saved to: {fullPath}" });
                        }
                        catch (Exception ex)
                        {
                            contentBlocks.Add(new TextContentBlock { Text = $"Warning: Image {imageNumber} could not be saved to disk: {ex.Message}" });
                        }
                    }
                }

                imageNumber++;
            }

            if (contentBlocks.Count == 0)
            {
                contentBlocks.Add(new TextContentBlock { Text = "Image edit completed, but no content was returned." });
            }

            return contentBlocks;
        }
        catch (Exception ex)
        {
            return
            [
                new TextContentBlock { Text = $"Image edit failed: {ex.Message}" }
            ];
        }
    }
}
