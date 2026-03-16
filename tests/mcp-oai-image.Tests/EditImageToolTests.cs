using FluentAssertions;
using McpOaiImage.Models;
using McpOaiImage.Services;
using McpOaiImage.Tools;
using ModelContextProtocol.Protocol;
using Moq;
using System.Text.Json;

namespace mcp_oai_image.Tests;

public sealed class EditImageToolTests : IDisposable
{
    private static readonly byte[] SourceImageBytes = [9, 8, 7, 6];
    private static readonly byte[] MaskImageBytes = [5, 4, 3, 2];
    private static readonly byte[] GeneratedImageBytes = [1, 3, 5, 7];

    private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public EditImageToolTests()
    {
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task EditImage_WithValidImagePath_ReadsFileCallsServiceAndReturnsContentBlocks()
    {
        const string prompt = "turn the sky orange";
        string imagePath = CreateTempFile(SourceImageBytes, "source.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult
                {
                    ImageBytes = GeneratedImageBytes,
                    RevisedPrompt = "Turn the sky a vivid orange at sunset"
                }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath)).ToList();

        service.VerifyAll();
        result.Should().HaveCount(2);
        result.OfType<TextContentBlock>().Single().Text.Should().Be("Image 1 revised prompt: Turn the sky a vivid orange at sunset");
        result.OfType<ImageContentBlock>().Single().DecodedData.ToArray().Should().Equal(GeneratedImageBytes);
    }

    [Fact]
    public async Task EditImage_WithOutputPath_SavesFileAndReportsPath()
    {
        const string prompt = "turn the sky orange";
        string imagePath = CreateTempFile(SourceImageBytes, "source.png");
        string outputPath = CreateUniqueTempDirectoryPath();

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.EditImageAsync(
                    prompt,
                    It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
                ]);

            EditImageTool sut = new(service.Object);

            List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, outputPath: outputPath)).ToList();
            string savedFilePath = Path.Combine(outputPath, "image_1.png");

            File.Exists(savedFilePath).Should().BeTrue();
            File.ReadAllBytes(savedFilePath).Should().Equal(GeneratedImageBytes);
            result.Should().ContainSingle(block => block is ImageContentBlock);
            result.OfType<TextContentBlock>().Select(block => block.Text)
                .Should().ContainSingle(text => text == $"Image 1 saved to: {savedFilePath}");
            service.VerifyAll();
        }
        finally
        {
            DeleteDirectoryIfExists(outputPath);
        }
    }

    [Fact]
    public async Task EditImage_WithNullOutputPath_DoesNotWriteFiles()
    {
        const string prompt = "brighten the subject";
        string imagePath = CreateTempFile(SourceImageBytes, "subject.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, outputPath: null)).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        result.OfType<TextContentBlock>().Should().BeEmpty();
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WithMissingImageFile_ReturnsMissingFileError()
    {
        string missingImagePath = Path.Combine(_tempDirectory, "missing.png");
        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        EditImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.EditImage("prompt", missingImagePath));

        result.Text.Should().Be($"Source image file was not found: {missingImagePath}");
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EditImage_WithMissingMaskFile_ReturnsMissingMaskError()
    {
        string imagePath = CreateTempFile(SourceImageBytes, "image.png");
        string missingMaskPath = Path.Combine(_tempDirectory, "missing-mask.png");
        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        EditImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.EditImage("prompt", imagePath, missingMaskPath));

        result.Text.Should().Be($"Mask image file was not found: {missingMaskPath}");
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EditImage_WithNullMaskPath_CallsServiceWithNullMaskBytes()
    {
        const string prompt = "brighten the subject";
        string imagePath = CreateTempFile(SourceImageBytes, "subject.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, maskPath: null)).ToList();

        result.OfType<ImageContentBlock>().Single().DecodedData.ToArray().Should().Equal(GeneratedImageBytes);
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WithJpegOutputFileFormat_PassesThroughToServiceAndReturnsJpegImageBlock()
    {
        const string prompt = "refine the illustration";
        string imagePath = CreateTempFile(SourceImageBytes, "refined-source.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                "jpeg",
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, outputFileFormat: "jpeg")).ToList();

        result.Should().ContainSingle();

        ImageContentBlock imageBlock = result.OfType<ImageContentBlock>().Single();
        imageBlock.MimeType.Should().Be("image/jpeg");
        imageBlock.DecodedData.ToArray().Should().Equal(GeneratedImageBytes);
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WithBackgroundAndCompression_PassesThrough()
    {
        const string prompt = "replace the background";
        string imagePath = CreateTempFile(SourceImageBytes, "background.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                85,
                "opaque",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, outputCompression: 85, background: "opaque")).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WhenServiceThrows_ReturnsErrorTextBlock()
    {
        const string prompt = "add dramatic lighting";
        string imagePath = CreateTempFile(SourceImageBytes, "dramatic.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("edit service failed"));

        EditImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.EditImage(prompt, imagePath));

        result.Text.Should().Be("Image edit failed: edit service failed");
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WithAdditionalImagePaths_ReadsAllFilesAndPassesToService()
    {
        const string prompt = "combine the logo with the photo";
        byte[] additionalImageBytes = [10, 20, 30, 40];
        string imagePath = CreateTempFile(SourceImageBytes, "photo.png");
        string additionalPath = CreateTempFile(additionalImageBytes, "logo.png");
        string additionalImagePathsJson = JsonSerializer.Serialize(new[] { additionalPath });

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                It.Is<List<byte[]>>(list => list.Count == 1 && list[0].SequenceEqual(additionalImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, additionalImagePaths: additionalImagePathsJson)).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        service.VerifyAll();
    }

    [Fact]
    public async Task EditImage_WithMissingAdditionalImageFile_ReturnsMissingFileError()
    {
        string imagePath = CreateTempFile(SourceImageBytes, "photo.png");
        string missingPath = Path.Combine(_tempDirectory, "missing-logo.png");
        string additionalImagePathsJson = JsonSerializer.Serialize(new[] { missingPath });

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        EditImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.EditImage("prompt", imagePath, additionalImagePaths: additionalImagePathsJson));

        result.Text.Should().Be($"Additional image file was not found: {missingPath}");
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EditImage_WithInvalidAdditionalImagePathsJson_ReturnsJsonError()
    {
        string imagePath = CreateTempFile(SourceImageBytes, "photo.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        EditImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.EditImage("prompt", imagePath, additionalImagePaths: "not valid json"));

        result.Text.Should().Be("additionalImagePaths must be a valid JSON array of file path strings.");
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EditImage_WithEmptyAdditionalImagePaths_PassesNullToService()
    {
        const string prompt = "brighten the photo";
        string imagePath = CreateTempFile(SourceImageBytes, "photo.png");

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.EditImageAsync(
                prompt,
                It.Is<byte[]>(bytes => bytes.SequenceEqual(SourceImageBytes)),
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = GeneratedImageBytes }
            ]);

        EditImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.EditImage(prompt, imagePath, additionalImagePaths: "[]")).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        service.VerifyAll();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private static string CreateUniqueTempDirectoryPath()
    {
        return Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    }

    private static void DeleteDirectoryIfExists(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private string CreateTempFile(byte[] bytes, string fileName)
    {
        string path = Path.Combine(_tempDirectory, fileName);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static async Task<TextContentBlock> GetSingleTextBlockAsync(Task<IEnumerable<ContentBlock>> task)
    {
        List<ContentBlock> blocks = (await task).ToList();
        blocks.Should().ContainSingle();
        return blocks.Single().Should().BeOfType<TextContentBlock>().Subject;
    }
}
