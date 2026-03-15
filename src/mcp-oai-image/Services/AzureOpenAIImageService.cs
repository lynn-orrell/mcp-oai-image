#pragma warning disable OPENAI001
using Azure;
using Azure.AI.OpenAI;
using Azure.Identity;
using McpOaiImage.Configuration;
using McpOaiImage.Models;
using Microsoft.Extensions.Options;
using OpenAI.Images;
using System.ClientModel;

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
