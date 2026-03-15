using FluentAssertions;
using McpOaiImage.Models;
using McpOaiImage.Services;
using McpOaiImage.Tools;
using ModelContextProtocol.Protocol;
using Moq;

namespace mcp_oai_image.Tests;

public class GenerateImageToolTests
{
    private static readonly byte[] TestImageBytes = [1, 2, 3, 4];

    [Fact]
    public async Task GenerateImage_WithDefaultOutputFileFormat_CallsServiceWithNullAndReturnsPngImageBlock()
    {
        const string prompt = "sunrise over mountains";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult
                {
                    ImageBytes = TestImageBytes
                }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt)).ToList();

        service.Verify(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()), Times.Once);
        service.VerifyNoOtherCalls();

        result.Should().ContainSingle();
        ImageContentBlock imageBlock = result.Single().Should().BeOfType<ImageContentBlock>().Subject;
        imageBlock.MimeType.Should().Be("image/png");
        imageBlock.DecodedData.ToArray().Should().Equal(TestImageBytes);
    }

    [Fact]
    public async Task GenerateImage_WithJpegOutputFileFormat_CallsServiceAndReturnsJpegImageBlock()
    {
        const string prompt = "a robot painting";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, "jpeg", null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult
                {
                    ImageBytes = TestImageBytes
                }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt, outputFileFormat: "jpeg")).ToList();

        service.VerifyAll();
        ImageContentBlock imageBlock = result.Single().Should().BeOfType<ImageContentBlock>().Subject;
        imageBlock.MimeType.Should().Be("image/jpeg");
        imageBlock.DecodedData.ToArray().Should().Equal(TestImageBytes);
    }

    [Fact]
    public async Task GenerateImage_WhenRevisedPromptAndBase64AreReturned_IncludesBothContentBlocks()
    {
        const string prompt = "a glowing city skyline";
        const string revisedPrompt = "A glowing futuristic city skyline at twilight";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, "webp", null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult
                {
                    RevisedPrompt = revisedPrompt,
                    ImageBytes = TestImageBytes
                }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt, outputFileFormat: "webp")).ToList();

        result.Should().HaveCount(2);
        result[0].Should().BeOfType<TextContentBlock>().Which.Text.Should().Be($"Image 1 revised prompt: {revisedPrompt}");

        ImageContentBlock imageBlock = result[1].Should().BeOfType<ImageContentBlock>().Subject;
        imageBlock.MimeType.Should().Be("image/webp");
        imageBlock.DecodedData.ToArray().Should().Equal(TestImageBytes);
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WithMultipleImages_ReturnsAllImageContentBlocks()
    {
        const string prompt = "two abstract concepts";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = TestImageBytes },
                new ImageGenerationResult { ImageBytes = TestImageBytes }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt, n: 2)).ToList();

        result.Should().HaveCount(2);
        result.Should().OnlyContain(block => block is ImageContentBlock);
        result.OfType<ImageContentBlock>().Select(block => block.DecodedData.ToArray())
            .Should().OnlyContain(bytes => bytes.SequenceEqual(TestImageBytes));
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WithNullOutputPath_DoesNotWriteFiles()
    {
        const string prompt = "sunrise over mountains";
        string outputPath = CreateUniqueTempDirectoryPath();

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = TestImageBytes }
                ]);

            GenerateImageTool sut = new(service.Object);

            List<ContentBlock> result = (await sut.GenerateImage(prompt, outputPath: null)).ToList();

            result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
            result.OfType<TextContentBlock>().Should().BeEmpty();
            Directory.Exists(outputPath).Should().BeFalse();
            service.VerifyAll();
        }
        finally
        {
            DeleteDirectoryIfExists(outputPath);
        }
    }

    [Fact]
    public async Task GenerateImage_WithOutputPath_SavesFileAndReportsPath()
    {
        const string prompt = "portrait sketch";
        string outputPath = CreateUniqueTempDirectoryPath();

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = TestImageBytes }
                ]);

            GenerateImageTool sut = new(service.Object);

            List<ContentBlock> result = (await sut.GenerateImage(prompt, outputPath: outputPath)).ToList();
            string savedFilePath = Path.Combine(outputPath, "image_1.png");

            File.Exists(savedFilePath).Should().BeTrue();
            File.ReadAllBytes(savedFilePath).Should().Equal(TestImageBytes);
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
    public async Task GenerateImage_WithOutputPathAndJpeg_SavesWithJpgExtension()
    {
        const string prompt = "portrait sketch";
        string outputPath = CreateUniqueTempDirectoryPath();

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.GenerateImageAsync(prompt, null, null, "jpeg", null, null, null, 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = TestImageBytes }
                ]);

            GenerateImageTool sut = new(service.Object);

            await sut.GenerateImage(prompt, outputFileFormat: "jpeg", outputPath: outputPath);

            string savedFilePath = Path.Combine(outputPath, "image_1.jpg");
            File.Exists(savedFilePath).Should().BeTrue();
            File.ReadAllBytes(savedFilePath).Should().Equal(TestImageBytes);
            service.VerifyAll();
        }
        finally
        {
            DeleteDirectoryIfExists(outputPath);
        }
    }

    [Fact]
    public async Task GenerateImage_WithOutputPathAndMultipleImages_SavesAllFiles()
    {
        const string prompt = "two abstract concepts";
        string outputPath = CreateUniqueTempDirectoryPath();

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 2, It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = TestImageBytes },
                    new ImageGenerationResult { ImageBytes = TestImageBytes }
                ]);

            GenerateImageTool sut = new(service.Object);

            List<ContentBlock> result = (await sut.GenerateImage(prompt, n: 2, outputPath: outputPath)).ToList();

            File.Exists(Path.Combine(outputPath, "image_1.png")).Should().BeTrue();
            File.Exists(Path.Combine(outputPath, "image_2.png")).Should().BeTrue();
            result.OfType<TextContentBlock>().Select(block => block.Text)
                .Should().HaveCount(2)
                .And.OnlyContain(text => text.Contains("saved to:"));
            service.VerifyAll();
        }
        finally
        {
            DeleteDirectoryIfExists(outputPath);
        }
    }

    [Fact]
    public async Task GenerateImage_WithOutputPathWhenFileExists_AppendsGuidSuffix()
    {
        const string prompt = "sunrise over mountains";
        string outputPath = CreateUniqueTempDirectoryPath();
        Directory.CreateDirectory(outputPath);
        string existingFilePath = Path.Combine(outputPath, "image_1.png");
        File.WriteAllBytes(existingFilePath, [0]);

        try
        {
            Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
            service
                .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
                .ReturnsAsync([
                    new ImageGenerationResult { ImageBytes = TestImageBytes }
                ]);

            GenerateImageTool sut = new(service.Object);

            List<ContentBlock> result = (await sut.GenerateImage(prompt, outputPath: outputPath)).ToList();
            string[] matchingFiles = Directory.GetFiles(outputPath, "image_1_*.png");

            matchingFiles.Should().ContainSingle();
            result.OfType<TextContentBlock>().Select(block => block.Text)
                .Should().ContainSingle(text => text == $"Image 1 saved to: {matchingFiles[0]}");
            service.VerifyAll();
        }
        finally
        {
            DeleteDirectoryIfExists(outputPath);
        }
    }

    [Fact]
    public async Task GenerateImage_WithAutoSize_CallsServiceWithAutoSize()
    {
        const string prompt = "portrait sketch";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, "auto", null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = TestImageBytes }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt, size: "auto")).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WithBackgroundTransparent_CallsServiceWithBackground()
    {
        const string prompt = "glass sculpture";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, "transparent", null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult { ImageBytes = TestImageBytes }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt, background: "transparent")).ToList();

        result.Should().ContainSingle().Which.Should().BeOfType<ImageContentBlock>();
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WithEmptyPrompt_ReturnsErrorTextBlock()
    {
        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        GenerateImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.GenerateImage("   "));

        result.Text.Should().Be("Image generation failed: prompt is required.");
        service.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task GenerateImage_WithInvalidImageCount_ReturnsErrorTextBlock(int imageCount)
    {
        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        GenerateImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.GenerateImage("valid prompt", n: imageCount));

        result.Text.Should().Be("Image generation failed: n must be between 1 and 10.");
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GenerateImage_WithInvalidOutputFileFormat_ReturnsErrorTextBlock()
    {
        const string prompt = "valid prompt";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, "invalid", null, null, null, 1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ArgumentException("Unsupported output file format 'invalid'.", "outputFileFormat"));

        GenerateImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.GenerateImage(prompt, outputFileFormat: "invalid"));

        result.Text.Should().Contain("Image generation failed: Unsupported output file format 'invalid'.");
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WhenServiceThrows_ReturnsErrorTextBlock()
    {
        const string prompt = "stormy ocean";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("service exploded"));

        GenerateImageTool sut = new(service.Object);

        TextContentBlock result = await GetSingleTextBlockAsync(sut.GenerateImage(prompt));

        result.Text.Should().Be("Image generation failed: service exploded");
        service.VerifyAll();
    }

    [Fact]
    public async Task GenerateImage_WhenRevisedPromptIsReturned_IncludesItInTextBlock()
    {
        const string prompt = "a whimsical forest";
        const string revisedPrompt = "A whimsical forest with glowing mushrooms";

        Mock<IAzureOpenAIImageService> service = new(MockBehavior.Strict);
        service
            .Setup(s => s.GenerateImageAsync(prompt, null, null, null, null, null, null, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new ImageGenerationResult
                {
                    RevisedPrompt = revisedPrompt,
                    ImageBytes = TestImageBytes
                }
            ]);

        GenerateImageTool sut = new(service.Object);

        List<ContentBlock> result = (await sut.GenerateImage(prompt)).ToList();

        result.OfType<TextContentBlock>().Select(block => block.Text)
            .Should().Contain($"Image 1 revised prompt: {revisedPrompt}");
        service.VerifyAll();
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

    private static async Task<TextContentBlock> GetSingleTextBlockAsync(Task<IEnumerable<ContentBlock>> task)
    {
        List<ContentBlock> blocks = (await task).ToList();
        blocks.Should().ContainSingle();
        return blocks.Single().Should().BeOfType<TextContentBlock>().Subject;
    }
}
