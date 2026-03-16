#pragma warning disable OPENAI001
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using McpOaiImage.Configuration;
using McpOaiImage.Models;
using Microsoft.Extensions.Options;
using OpenAI.Images;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;

namespace McpOaiImage.Services;

public class AzureOpenAIImageService : IAzureOpenAIImageService
{
    private readonly ImageClient _imageClient;

    public AzureOpenAIImageService(IOptions<AzureOpenAIOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        AzureOpenAIOptions azureOpenAIOptions = options.Value;
        azureOpenAIOptions.Validate();

        Uri endpoint = new(azureOpenAIOptions.Endpoint);
        AzureOpenAIClientOptions clientOptions = CreateClientOptions(azureOpenAIOptions.ApiVersion);

        AzureOpenAIClient client = azureOpenAIOptions.AuthMethod switch
        {
            AuthMethod.ApiKey => new AzureOpenAIClient(endpoint, new ApiKeyCredential(azureOpenAIOptions.ApiKey!), clientOptions),
            AuthMethod.AzureIdentity => new AzureOpenAIClient(endpoint, new DefaultAzureCredential(), clientOptions),
            _ => throw new InvalidOperationException($"Unsupported authentication method '{azureOpenAIOptions.AuthMethod}'.")
        };

        _imageClient = client.GetImageClient(azureOpenAIOptions.DeploymentName);
    }

    public async Task<List<ImageGenerationResult>> GenerateImageAsync(
        string prompt,
        string? size = null,
        string? quality = null,
        string? outputFileFormat = null,
        int? outputCompression = null,
        string? background = null,
        string? moderation = null,
        int n = 1,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new ArgumentException("Prompt is required.", nameof(prompt));
        }

        if (n <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), n, "Image count must be greater than zero.");
        }

        ImageGenerationOptions options = new()
        {
            Size = MapSize(size),
            Quality = MapQuality(quality),
            OutputFileFormat = MapOutputFileFormat(outputFileFormat),
            OutputCompressionFactor = outputCompression,
            Background = MapBackground(background),
            ModerationLevel = MapModeration(moderation)
        };

        try
        {
            var response = await _imageClient.GenerateImagesAsync(prompt, n, options, cancellationToken).ConfigureAwait(false);
            return MapResults(response.Value);
        }
        catch (RequestFailedException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image generation failed: {ex.Message}", ex);
        }
        catch (ClientResultException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image generation failed: {ex.Message}", ex);
        }
    }

    public async Task<List<ImageGenerationResult>> EditImageAsync(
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
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new ArgumentException("Prompt is required.", nameof(prompt));
        }

        ArgumentNullException.ThrowIfNull(imageBytes);

        if (imageBytes.Length == 0)
        {
            throw new ArgumentException("Image bytes are required.", nameof(imageBytes));
        }

        if (additionalImages is { Count: > 0 })
        {
            return await EditMultipleImagesAsync(
                prompt, imageBytes, additionalImages, maskBytes,
                size, quality, inputFidelity, outputFileFormat, outputCompression, background,
                cancellationToken).ConfigureAwait(false);
        }

        ImageEditOptions options = new()
        {
            Size = MapSize(size),
            Quality = MapQuality(quality),
            InputFidelity = MapInputFidelity(inputFidelity),
            OutputFileFormat = MapOutputFileFormat(outputFileFormat),
            OutputCompressionFactor = outputCompression,
            Background = MapBackground(background)
        };

        try
        {
            using MemoryStream imageStream = new(imageBytes, writable: false);

            if (maskBytes is { Length: > 0 })
            {
                using MemoryStream maskStream = new(maskBytes, writable: false);
                var response = await _imageClient.GenerateImageEditsAsync(
                    imageStream,
                    "image.png",
                    prompt,
                    maskStream,
                    "mask.png",
                    1,
                    options,
                    cancellationToken).ConfigureAwait(false);

                return MapResults(response.Value);
            }

            var imageEditResponse = await _imageClient.GenerateImageEditsAsync(
                imageStream,
                "image.png",
                prompt,
                1,
                options,
                cancellationToken).ConfigureAwait(false);

            return MapResults(imageEditResponse.Value);
        }
        catch (RequestFailedException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image edit failed: {ex.Message}", ex);
        }
        catch (ClientResultException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image edit failed: {ex.Message}", ex);
        }
    }

    private async Task<List<ImageGenerationResult>> EditMultipleImagesAsync(
        string prompt,
        byte[] primaryImageBytes,
        List<byte[]> additionalImages,
        byte[]? maskBytes,
        string? size,
        string? quality,
        string? inputFidelity,
        string? outputFileFormat,
        int? outputCompression,
        string? background,
        CancellationToken cancellationToken)
    {
        using var multipartContent = new MultipartFormDataContent();

        multipartContent.Add(new ByteArrayContent(primaryImageBytes), "image[]", "image_0.png");
        for (int i = 0; i < additionalImages.Count; i++)
        {
            multipartContent.Add(new ByteArrayContent(additionalImages[i]), "image[]", $"image_{i + 1}.png");
        }

        multipartContent.Add(new StringContent(prompt), "prompt");

        if (maskBytes is { Length: > 0 })
        {
            multipartContent.Add(new ByteArrayContent(maskBytes), "mask", "mask.png");
        }

        AddOptionIfNotNull(multipartContent, "size", size);
        AddOptionIfNotNull(multipartContent, "quality", quality);
        AddOptionIfNotNull(multipartContent, "input_fidelity", inputFidelity);
        AddOptionIfNotNull(multipartContent, "output_format", outputFileFormat);
        AddOptionIfNotNull(multipartContent, "background", background);

        if (outputCompression is not null)
        {
            multipartContent.Add(new StringContent(outputCompression.Value.ToString()), "output_compression");
        }

        try
        {
            byte[] requestBytes = await multipartContent.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            string contentType = multipartContent.Headers.ContentType!.ToString();

            BinaryContent binaryContent = BinaryContent.Create(BinaryData.FromBytes(requestBytes));
            RequestOptions requestOptions = new() { CancellationToken = cancellationToken };

            ClientResult result = await _imageClient.GenerateImageEditsAsync(binaryContent, contentType, requestOptions).ConfigureAwait(false);

            return ParseRawEditResponse(result.GetRawResponse());
        }
        catch (RequestFailedException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image edit failed: {ex.Message}", ex);
        }
        catch (ClientResultException ex)
        {
            throw new InvalidOperationException($"Azure OpenAI image edit failed: {ex.Message}", ex);
        }
    }

    private static List<ImageGenerationResult> ParseRawEditResponse(PipelineResponse response)
    {
        List<ImageGenerationResult> results = [];

        using JsonDocument doc = JsonDocument.Parse(response.Content);
        JsonElement root = doc.RootElement;

        if (!root.TryGetProperty("data", out JsonElement dataArray))
        {
            return results;
        }

        foreach (JsonElement item in dataArray.EnumerateArray())
        {
            byte[]? imageBytes = null;
            string? revisedPrompt = null;

            if (item.TryGetProperty("b64_json", out JsonElement b64Element))
            {
                imageBytes = Convert.FromBase64String(b64Element.GetString()!);
            }

            if (item.TryGetProperty("revised_prompt", out JsonElement promptElement))
            {
                revisedPrompt = promptElement.GetString();
            }

            results.Add(new ImageGenerationResult
            {
                ImageBytes = imageBytes,
                RevisedPrompt = revisedPrompt
            });
        }

        return results;
    }

    private static void AddOptionIfNotNull(MultipartFormDataContent content, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            content.Add(new StringContent(value), name);
        }
    }

    private static AzureOpenAIClientOptions CreateClientOptions(string? apiVersion)
    {
        if (string.IsNullOrWhiteSpace(apiVersion))
        {
            return new AzureOpenAIClientOptions();
        }

        string normalized = apiVersion.Trim();
        return normalized switch
        {
            "2024-06-01" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_06_01),
            "2024-08-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_08_01_Preview),
            "2024-09-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_09_01_Preview),
            "2024-10-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_10_01_Preview),
            "2024-10-21" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_10_21),
            "2024-12-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2024_12_01_Preview),
            "2025-01-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2025_01_01_Preview),
            "2025-03-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2025_03_01_Preview),
            "2025-04-01-preview" => new AzureOpenAIClientOptions(AzureOpenAIClientOptions.ServiceVersion.V2025_04_01_Preview),
            _ => throw new InvalidOperationException($"Unsupported Azure OpenAI API version '{apiVersion}'.")
        };
    }

    private static GeneratedImageSize? MapSize(string? size)
    {
        if (string.IsNullOrWhiteSpace(size))
        {
            return null;
        }

        string normalized = size.Trim();
        return normalized switch
        {
            "1024x1024" => GeneratedImageSize.W1024xH1024,
            "1024x1536" => GeneratedImageSize.W1024xH1536,
            "1536x1024" => GeneratedImageSize.W1536xH1024,
            "auto" => GeneratedImageSize.Auto,
            _ => throw new ArgumentException($"Unsupported image size '{size}'.", nameof(size))
        };
    }

    private static GeneratedImageQuality? MapQuality(string? quality)
    {
        if (string.IsNullOrWhiteSpace(quality))
        {
            return null;
        }

        string normalized = quality.Trim().ToLowerInvariant();
        return normalized switch
        {
            "low" => GeneratedImageQuality.LowQuality,
            "medium" => GeneratedImageQuality.MediumQuality,
            "high" => GeneratedImageQuality.HighQuality,
            "auto" => GeneratedImageQuality.Auto,
            _ => throw new ArgumentException($"Unsupported image quality '{quality}'.", nameof(quality))
        };
    }

    private static GeneratedImageFileFormat? MapOutputFileFormat(string? outputFileFormat)
    {
        if (string.IsNullOrWhiteSpace(outputFileFormat))
        {
            return null;
        }

        string normalized = outputFileFormat.Trim().ToLowerInvariant();
        return normalized switch
        {
            "png" => GeneratedImageFileFormat.Png,
            "jpeg" or "jpg" => GeneratedImageFileFormat.Jpeg,
            "webp" => GeneratedImageFileFormat.Webp,
            _ => throw new ArgumentException($"Unsupported output file format '{outputFileFormat}'.", nameof(outputFileFormat))
        };
    }

    private static ImageInputFidelity? MapInputFidelity(string? inputFidelity)
    {
        if (string.IsNullOrWhiteSpace(inputFidelity))
        {
            return null;
        }

        string normalized = inputFidelity.Trim().ToLowerInvariant();
        return normalized switch
        {
            "low" => ImageInputFidelity.Low,
            "high" => ImageInputFidelity.High,
            _ => throw new ArgumentException($"Unsupported input fidelity '{inputFidelity}'.", nameof(inputFidelity))
        };
    }

    private static GeneratedImageBackground? MapBackground(string? background)
    {
        if (string.IsNullOrWhiteSpace(background))
        {
            return null;
        }

        string normalized = background.Trim().ToLowerInvariant();
        return normalized switch
        {
            "transparent" => GeneratedImageBackground.Transparent,
            "opaque" => GeneratedImageBackground.Opaque,
            "auto" => GeneratedImageBackground.Auto,
            _ => throw new ArgumentException($"Unsupported background '{background}'.", nameof(background))
        };
    }

    private static GeneratedImageModerationLevel? MapModeration(string? moderation)
    {
        if (string.IsNullOrWhiteSpace(moderation))
        {
            return null;
        }

        string normalized = moderation.Trim().ToLowerInvariant();
        return normalized switch
        {
            "auto" => GeneratedImageModerationLevel.Auto,
            "low" => GeneratedImageModerationLevel.Low,
            _ => throw new ArgumentException($"Unsupported moderation level '{moderation}'.", nameof(moderation))
        };
    }

    private static List<ImageGenerationResult> MapResults(GeneratedImageCollection images)
    {
        List<ImageGenerationResult> results = [];

        foreach (GeneratedImage image in images)
        {
            results.Add(new ImageGenerationResult
            {
                ImageBytes = image.ImageBytes?.ToArray(),
                RevisedPrompt = image.RevisedPrompt
            });
        }

        return results;
    }
}
#pragma warning restore OPENAI001
