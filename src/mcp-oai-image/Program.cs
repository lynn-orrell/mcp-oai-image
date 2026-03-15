using McpOaiImage.Configuration;
using McpOaiImage.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

namespace McpOaiImage;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        string transport = ResolveTransport(args);

        if (string.Equals(transport, "http", StringComparison.OrdinalIgnoreCase))
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            AddAzureOpenAIEnvironmentOverrides(builder.Configuration);
            RegisterServices(builder.Services, builder.Configuration);

            builder.Services.AddMcpServer()
                .WithHttpTransport()
                .WithToolsFromAssembly();

            WebApplication app = builder.Build();
            app.MapMcp();

            int port = builder.Configuration.GetValue<int>("HttpPort", 3001);
            await app.RunAsync($"http://localhost:{port}");
            return;
        }

        HostApplicationBuilder builderForStdio = Host.CreateApplicationBuilder(args);
        builderForStdio.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        AddAzureOpenAIEnvironmentOverrides(builderForStdio.Configuration);
        RegisterServices(builderForStdio.Services, builderForStdio.Configuration);

        builderForStdio.Services.AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly();

        await builderForStdio.Build().RunAsync();
    }

    private static string ResolveTransport(string[] args)
    {
        for (int index = 0; index < args.Length - 1; index++)
        {
            if (string.Equals(args[index], "--transport", StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeTransport(args[index + 1]);
            }
        }

        return NormalizeTransport(Environment.GetEnvironmentVariable("MCP_TRANSPORT"));
    }

    private static string NormalizeTransport(string? transport)
    {
        return string.Equals(transport, "http", StringComparison.OrdinalIgnoreCase)
            ? "http"
            : "stdio";
    }

    private static void AddAzureOpenAIEnvironmentOverrides(ConfigurationManager configuration)
    {
        Dictionary<string, string?> overrides = [];

        if (Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT") is { } endpoint)
            overrides["AzureOpenAI:Endpoint"] = endpoint;
        if (Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY") is { } apiKey)
            overrides["AzureOpenAI:ApiKey"] = apiKey;
        if (Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT_NAME") is { } deploymentName)
            overrides["AzureOpenAI:DeploymentName"] = deploymentName;
        if (Environment.GetEnvironmentVariable("AZURE_OPENAI_API_VERSION") is { } apiVersion)
            overrides["AzureOpenAI:ApiVersion"] = apiVersion;

        if (overrides.Count > 0)
            configuration.AddInMemoryCollection(overrides);
    }

    private static void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AzureOpenAIOptions>(configuration.GetSection("AzureOpenAI"));
        services.AddSingleton<IAzureOpenAIImageService, AzureOpenAIImageService>();
    }
}
