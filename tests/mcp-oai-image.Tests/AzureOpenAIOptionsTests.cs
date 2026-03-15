using FluentAssertions;
using McpOaiImage.Configuration;

namespace mcp_oai_image.Tests;

public class AzureOpenAIOptionsTests
{
    [Fact]
    public void Validate_WithApiKeyConfiguration_DoesNotThrow()
    {
        AzureOpenAIOptions options = new()
        {
            Endpoint = "https://example.openai.azure.com/",
            DeploymentName = "image-1",
            ApiKey = "test-api-key",
            AuthMethod = AuthMethod.ApiKey
        };

        Action act = options.Validate;

        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_WithAzureIdentity_DoesNotRequireApiKey()
    {
        AzureOpenAIOptions options = new()
        {
            Endpoint = "https://example.openai.azure.com/",
            DeploymentName = "image-1",
            AuthMethod = AuthMethod.AzureIdentity
        };

        Action act = options.Validate;

        act.Should().NotThrow();
    }

    [Fact]
    public void Validate_WithoutEndpoint_ThrowsInvalidOperationException()
    {
        AzureOpenAIOptions options = new()
        {
            DeploymentName = "image-1",
            ApiKey = "test-api-key"
        };

        Action act = options.Validate;

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("AzureOpenAI:Endpoint is required.");
    }

    [Fact]
    public void Validate_WithoutDeploymentName_ThrowsInvalidOperationException()
    {
        AzureOpenAIOptions options = new()
        {
            Endpoint = "https://example.openai.azure.com/",
            ApiKey = "test-api-key"
        };

        Action act = options.Validate;

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("AzureOpenAI:DeploymentName is required.");
    }

    [Fact]
    public void Validate_WithApiKeyAuthAndMissingApiKey_ThrowsInvalidOperationException()
    {
        AzureOpenAIOptions options = new()
        {
            Endpoint = "https://example.openai.azure.com/",
            DeploymentName = "image-1",
            AuthMethod = AuthMethod.ApiKey
        };

        Action act = options.Validate;

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("AzureOpenAI:ApiKey is required when AuthMethod is ApiKey.");
    }

    [Fact]
    public void Constructor_Defaults_AreExpected()
    {
        AzureOpenAIOptions options = new();

        options.ApiVersion.Should().Be("2025-04-01-preview");
        options.AuthMethod.Should().Be(AuthMethod.ApiKey);
    }
}
