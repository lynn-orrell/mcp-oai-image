namespace McpOaiImage.Configuration;

public class AzureOpenAIOptions
{
    public string Endpoint { get; set; } = string.Empty;

    public string? ApiKey { get; set; }

    public string DeploymentName { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = "2025-04-01-preview";

    public AuthMethod AuthMethod { get; set; } = AuthMethod.ApiKey;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Endpoint))
        {
            throw new InvalidOperationException("AzureOpenAI:Endpoint is required.");
        }

        if (string.IsNullOrWhiteSpace(DeploymentName))
        {
            throw new InvalidOperationException("AzureOpenAI:DeploymentName is required.");
        }

        if (AuthMethod == AuthMethod.ApiKey && string.IsNullOrWhiteSpace(ApiKey))
        {
            throw new InvalidOperationException("AzureOpenAI:ApiKey is required when AuthMethod is ApiKey.");
        }
    }
}
