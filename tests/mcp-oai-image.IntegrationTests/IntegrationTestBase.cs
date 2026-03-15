using McpOaiImage.Configuration;
using McpOaiImage.Services;
using Microsoft.Extensions.Options;

namespace McpOaiImage.IntegrationTests;

public abstract class IntegrationTestBase
{
    protected static bool HasRequiredCredentials()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT"))
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME")))
        {
            return false;
        }

        // Either API key or Azure Identity auth is sufficient
        var authMethod = ResolveAuthMethod();
        return authMethod == AuthMethod.AzureIdentity
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"));
    }

    protected static IAzureOpenAIImageService CreateService()
    {
        var options = new AzureOpenAIOptions
        {
            Endpoint = Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")!,
            ApiKey = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"),
            DeploymentName = Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME")!,
            ApiVersion = Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION") ?? "2025-04-01-preview",
            AuthMethod = ResolveAuthMethod()
        };
        return new AzureOpenAIImageService(Options.Create(options));
    }

    private static AuthMethod ResolveAuthMethod()
    {
        var authMethodEnv = Environment.GetEnvironmentVariable("AZURE_OPENAI_AUTH_METHOD");
        return string.Equals(authMethodEnv, "AzureIdentity", StringComparison.OrdinalIgnoreCase)
            ? AuthMethod.AzureIdentity
            : AuthMethod.ApiKey;
    }
}
