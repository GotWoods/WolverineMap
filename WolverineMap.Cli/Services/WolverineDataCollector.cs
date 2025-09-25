using System.Diagnostics;
using System.Text.RegularExpressions;
using WolverineMap.Cli.Models;

namespace WolverineMap.Cli.Services;

public class WolverineDataCollector
{
    public async Task<ServiceReport> CollectServiceDataAsync(string servicePath, string serviceName)
    {
        var (messageRoutes, sendingEndpoints) = await GetWolverineDataAsync(servicePath);

        return new ServiceReport
        {
            ServiceName = serviceName,
            ServiceVersion = "1.0.0",
            ReportedAt = DateTime.UtcNow,
            MessageRoutes = messageRoutes,
            SendingEndpoints = sendingEndpoints
        };
    }

    private async Task<(List<MessageRoute> messageRoutes, List<SendingEndpoint> sendingEndpoints)> GetWolverineDataAsync(string servicePath)
    {
        var jsonFile = Path.Combine(servicePath, "wolverinecli.json");

        // Clean up any existing file
        if (File.Exists(jsonFile))
        {
            File.Delete(jsonFile);
        }

        // Generate the JSON file
        await RunDotnetCommandAsync(servicePath, "describe -f wolverinecli.json");

        if (!File.Exists(jsonFile))
        {
            throw new InvalidOperationException("Failed to generate wolverinecli.json file");
        }

        var content = await File.ReadAllTextAsync(jsonFile);

        // Clean up the file
        File.Delete(jsonFile);

        return ParseWolverineData(content);
    }

    private async Task<string> RunDotnetCommandAsync(string servicePath, string arguments)
    {
        var processInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"run -- {arguments}",
            WorkingDirectory = servicePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(processInfo);
        if (process == null)
        {
            throw new InvalidOperationException("Failed to start dotnet process");
        }

        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Command failed: {error}");
        }

        return output;
    }

    private (List<MessageRoute> messageRoutes, List<SendingEndpoint> sendingEndpoints) ParseWolverineData(string content)
    {
        var messageRoutes = new List<MessageRoute>();
        var sendingEndpoints = new List<SendingEndpoint>();

        var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        string currentTransport = "";

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();

            // Skip empty lines and headers
            if (string.IsNullOrWhiteSpace(trimmedLine) || trimmedLine.StartsWith("##"))
                continue;

            // Check for transport section headers
            if (IsTransportHeader(trimmedLine))
            {
                currentTransport = trimmedLine;
                continue;
            }

            // Parse endpoint lines
            if (trimmedLine.Contains("://") && trimmedLine.Contains("Incoming:"))
            {
                var endpoint = ParseEndpointLine(trimmedLine, currentTransport);
                if (endpoint != null)
                {
                    if (endpoint.IsIncoming && !ShouldFilterInboundEndpoint(endpoint.Uri, endpoint.MessageType))
                    {
                        messageRoutes.Add(new MessageRoute
                        {
                            MessageType = endpoint.MessageType,
                            Destination = endpoint.Uri,
                            ContentType = DetermineContentType(endpoint.Uri)
                        });
                    }
                    else if (!endpoint.IsIncoming && !ShouldFilterOutboundEndpoint(endpoint.Uri))
                    {
                        sendingEndpoints.Add(new SendingEndpoint
                        {
                            Uri = endpoint.Uri,
                            Name = endpoint.MessageType,
                            Mode = "Buffered",
                            Serializers = new List<string> { "DefaultSerializer" }
                        });
                    }
                }
            }
        }

        return (messageRoutes, sendingEndpoints);
    }

    private class ParsedEndpoint
    {
        public string Uri { get; set; } = "";
        public string MessageType { get; set; } = "";
        public bool IsIncoming { get; set; }
    }

    private bool IsTransportHeader(string line)
    {
        return line.Contains("Local (In Memory)") ||
               line.Contains("Azure Service Bus") ||
               line.Contains("Simple Database Control");
    }

    private ParsedEndpoint? ParseEndpointLine(string line, string transport)
    {
        // Example: asb://queue/addsearchentry_dev_desktop, Incoming: False, Reply Uri: False
        var parts = line.Split(',');
        if (parts.Length < 2) return null;

        var uri = parts[0].Trim();
        var incomingPart = parts[1].Trim();

        if (!incomingPart.StartsWith("Incoming:")) return null;

        var isIncoming = incomingPart.Contains("True");
        var messageType = ExtractMessageTypeFromUri(uri);

        return new ParsedEndpoint
        {
            Uri = uri,
            MessageType = messageType,
            IsIncoming = isIncoming
        };
    }

    private string ExtractMessageTypeFromUri(string uri)
    {
        // Extract message type from URI
        var lastSlash = uri.LastIndexOf('/');
        if (lastSlash >= 0 && lastSlash < uri.Length - 1)
        {
            return uri.Substring(lastSlash + 1);
        }
        return uri;
    }

    private string DetermineContentType(string uri)
    {
        if (uri.StartsWith("asb://")) return "application/json";
        if (uri.StartsWith("local://")) return "application/json";
        return "application/json";
    }

    private bool ShouldFilterInboundEndpoint(string uri, string messageType)
    {
        // Filter out local:// and dbcontrol:// URIs and authorization contexts
        return uri.StartsWith("local://") ||
               uri.StartsWith("dbcontrol://") ||
               messageType.Contains("microsoft.aspnetcore.authorization.authorizationhandlercontext");
    }


    private bool ShouldFilterOutboundEndpoint(string uri)
    {
        // Filter out local:// and dbcontrol:// URIs for outbound, and wolverine dead letter queue
        return uri.StartsWith("local://") ||
               uri.StartsWith("dbcontrol://") ||
               uri.Contains("wolverine-dead-letter-queue");
    }
}