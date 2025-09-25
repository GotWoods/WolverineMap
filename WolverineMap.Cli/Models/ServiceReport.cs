namespace WolverineMap.Cli.Models;

public class ServiceReport
{
    public string ServiceName { get; set; } = string.Empty;
    public string ServiceVersion { get; set; } = string.Empty;
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;
    public List<MessageRoute> MessageRoutes { get; set; } = new();
    public List<SendingEndpoint> SendingEndpoints { get; set; } = new();
}

public class MessageRoute
{
    public string MessageType { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}

public class SendingEndpoint
{
    public string Uri { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public List<string> Serializers { get; set; } = new();
}