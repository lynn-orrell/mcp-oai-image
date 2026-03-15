using McpOaiImage.Configuration;
using McpOaiImage.Models;
using McpOaiImage.Services;
using Microsoft.Extensions.Options;

namespace McpOaiImage.IntegrationTests;

public class ImageGenerationIntegrationTests : IntegrationTestBase
{
    private const string ValidPrompt = "A simple red square icon on a white background";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithValidPrompt_ReturnsResult()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        IAzureOpenAIImageService sut = CreateService();

        List<ImageGenerationResult> result = await sut.GenerateImageAsync(ValidPrompt);

        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithDefaultOutputFileFormat_ReturnsBase64Result()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        IAzureOpenAIImageService sut = CreateService();

        List<ImageGenerationResult> result = await sut.GenerateImageAsync(ValidPrompt);

        Assert.NotNull(result);
        Assert.NotEmpty(result);
        Assert.Contains(result, image => image.ImageBytes is { Length: > 0 });
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithValidPrompt_ReturnsImageBytesThatCanBeSavedToDisk()
    {
        if (!HasRequiredCredentials())
        {
            return;
        }

        string outputDir = Path.Combine(Path.GetTempPath(), $"mcp-oai-image-test-{Guid.NewGuid():N}");

        try
        {
            IAzureOpenAIImageService sut = CreateService();

            List<ImageGenerationResult> result = await sut.GenerateImageAsync(
                "A simple blue circle on a white background",
                outputFileFormat: "png");

            Assert.NotNull(result);
            Assert.NotEmpty(result);

            var firstResult = result[0];
            Assert.NotNull(firstResult.ImageBytes);
            Assert.NotEmpty(firstResult.ImageBytes);

            Directory.CreateDirectory(outputDir);
            string outputFile = Path.Combine(outputDir, "test_output.png");
            File.WriteAllBytes(outputFile, firstResult.ImageBytes);

            Assert.True(File.Exists(outputFile));
            Assert.True(new FileInfo(outputFile).Length > 0);
        }
        finally
        {
            if (Directory.Exists(outputDir))
            {
                Directory.Delete(outputDir, recursive: true);
            }
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithSpecificSize_ReturnsResult()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        IAzureOpenAIImageService sut = CreateService();

        List<ImageGenerationResult> result = await sut.GenerateImageAsync(
            ValidPrompt,
            size: "1536x1024");

        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithHighQuality_ReturnsResult()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        IAzureOpenAIImageService sut = CreateService();

        List<ImageGenerationResult> result = await sut.GenerateImageAsync(
            ValidPrompt,
            quality: "high");

        Assert.NotNull(result);
        Assert.NotEmpty(result);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithEmptyPrompt_ThrowsArgumentException()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        IAzureOpenAIImageService sut = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() => sut.GenerateImageAsync(string.Empty));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GenerateImage_WithBadEndpoint_RaisesException()
    {
        if (!HasRequiredCredentials())
        {
            // Skip - credentials are required for this integration test.
            return;
        }

        AzureOpenAIOptions options = new()
        {
            Endpoint = "https://127.0.0.1:1",
            ApiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"),
            DeploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME")!,
            ApiVersion = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION") ?? "2025-04-01-preview",
            AuthMethod = string.Equals(Environment.GetEnvironmentVariable("AZURE_OPENAI_AUTH_METHOD"), "AzureIdentity", StringComparison.OrdinalIgnoreCase)
                ? AuthMethod.AzureIdentity
                : AuthMethod.ApiKey
        };

        IAzureOpenAIImageService sut = new AzureOpenAIImageService(Options.Create(options));

        await Assert.ThrowsAnyAsync<Exception>(() => sut.GenerateImageAsync(ValidPrompt));
    }
}
