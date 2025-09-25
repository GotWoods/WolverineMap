namespace WolverineMap.Service.Models;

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

public class MessageFlow
{
    public string MessageType { get; set; } = string.Empty;
    public string SourceService { get; set; } = string.Empty;
    public string TargetService { get; set; } = string.Empty;
    public string Transport { get; set; } = string.Empty;
    public string EndpointName { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty; // "Inbound" or "Outbound"
}

public class ServiceMap
{
    public List<ServiceInfo> Services { get; set; } = new();
    public List<MessageFlow> MessageFlows { get; set; } = new();
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}

public class ServiceInfo
{
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public DateTime LastReported { get; set; }
    public List<MessageRoute> IncomingRoutes { get; set; } = new();
    public List<SendingEndpoint> OutgoingEndpoints { get; set; } = new();
    public List<ServiceMessage> InboundMessages { get; set; } = new();
    public List<ServiceMessage> OutboundMessages { get; set; } = new();
}

public class ServiceMessage
{
    public string MessageType { get; set; } = string.Empty;
    public string SourceService { get; set; } = string.Empty;
    public string TargetService { get; set; } = string.Empty;
    public string Transport { get; set; } = string.Empty;
    public string EndpointName { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty; // "Inbound" or "Outbound"
}