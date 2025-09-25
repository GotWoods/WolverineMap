using System.Collections.Concurrent;
using WolverineMap.Service.Models;

namespace WolverineMap.Service.Services;

public class InMemoryServiceMapRepository : IServiceMapRepository
{
    private readonly ConcurrentDictionary<string, ServiceInfo> _services = new();

    public Task ReportServiceAsync(ServiceReport serviceReport)
    {
        var serviceInfo = new ServiceInfo
        {
            Name = serviceReport.ServiceName,
            Version = serviceReport.ServiceVersion,
            LastReported = serviceReport.ReportedAt,
            IncomingRoutes = serviceReport.MessageRoutes,
            OutgoingEndpoints = serviceReport.SendingEndpoints,
            InboundMessages = BuildInboundMessages(serviceReport),
            OutboundMessages = BuildOutboundMessages(serviceReport)
        };

        _services.AddOrUpdate(serviceReport.ServiceName, serviceInfo, (key, existing) => serviceInfo);

        return Task.CompletedTask;
    }

    public Task<List<ServiceInfo>> GetAllServicesAsync()
    {
        return Task.FromResult(_services.Values.ToList());
    }

    public Task<ServiceInfo?> GetServiceAsync(string serviceName)
    {
        _services.TryGetValue(serviceName, out var service);
        return Task.FromResult(service);
    }

    public Task<ServiceMap> GetServiceMapAsync()
    {
        var services = _services.Values.ToList();
        var messageFlows = BuildMessageFlows(services);

        return Task.FromResult(new ServiceMap
        {
            Services = services,
            MessageFlows = messageFlows,
            GeneratedAt = DateTime.UtcNow
        });
    }

    private List<MessageFlow> BuildMessageFlows(List<ServiceInfo> services)
    {
        var flows = new List<MessageFlow>();

        // Build flows from incoming routes (what services receive)
        foreach (var service in services)
        {
            foreach (var route in service.IncomingRoutes)
            {
                var flow = new MessageFlow
                {
                    MessageType = route.MessageType,
                    SourceService = DetermineSourceService(route, services),
                    TargetService = service.Name,
                    Transport = ExtractTransport(route.Destination),
                    EndpointName = route.Destination,
                    Direction = "Inbound"
                };

                if (!string.IsNullOrEmpty(flow.SourceService) && !route.Destination.StartsWith("asb://topic/"))
                {
                    flows.Add(flow);
                }
            }
        }

        // Build flows from outgoing endpoints (what services send)
        foreach (var service in services)
        {
            foreach (var endpoint in service.OutgoingEndpoints)
            {
                var targetService = DetermineTargetService(endpoint, services);

                // Create flows for messages this service sends out
                var flow = new MessageFlow
                {
                    MessageType = ExtractMessageTypeFromEndpoint(endpoint),
                    SourceService = service.Name,
                    TargetService = targetService,
                    Transport = ExtractTransportFromUri(endpoint.Uri),
                    EndpointName = endpoint.Uri,
                    Direction = "Outbound"
                };

                // Avoid duplicates and ensure we have a valid target, and filter out asb://topic/ endpoints
                if (!string.IsNullOrEmpty(flow.TargetService) &&
                    !endpoint.Uri.StartsWith("asb://topic/") &&
                    !flows.Any(f => f.SourceService == flow.SourceService &&
                                   f.TargetService == flow.TargetService &&
                                   f.MessageType == flow.MessageType &&
                                   f.EndpointName == flow.EndpointName))
                {
                    flows.Add(flow);
                }
            }
        }

        return flows;
    }

    private string DetermineSourceService(MessageRoute route, List<ServiceInfo> services)
    {
        var queueName = ExtractQueueNameFromDestination(route.Destination);
        if (string.IsNullOrEmpty(queueName)) return "External";

        foreach (var service in services)
        {
            if (service.OutgoingEndpoints.Any(e =>
                ExtractQueueNameFromUri(e.Uri).Equals(queueName, StringComparison.OrdinalIgnoreCase)))
            {
                return service.Name;
            }
        }

        return "External";
    }

    private string DetermineTargetService(SendingEndpoint endpoint, List<ServiceInfo> services)
    {
        var queueName = ExtractQueueNameFromUri(endpoint.Uri);
        if (string.IsNullOrEmpty(queueName)) return "External";

        foreach (var service in services)
        {
            if (service.IncomingRoutes.Any(r =>
                ExtractQueueNameFromDestination(r.Destination).Equals(queueName, StringComparison.OrdinalIgnoreCase)))
            {
                return service.Name;
            }
        }

        return "External";
    }

    private string ExtractMessageTypeFromEndpoint(SendingEndpoint endpoint)
    {
        // Extract message type from endpoint name or URI
        if (!string.IsNullOrEmpty(endpoint.Name))
        {
            // Handle dot-separated names like "grc.messaging.rating.ratetransport"
            if (endpoint.Name.Contains('.'))
            {
                var parts = endpoint.Name.Split('.');
                if (parts.Length > 1)
                {
                    return string.Join(".", parts.TakeLast(2)); // Take last two parts
                }
                return parts.Last(); // Take just the last part if only one dot
            }

            // Handle underscore-separated names like "addsearchentry_dev_desktop"
            // or simple names - return the full name as message type
            return endpoint.Name;
        }

        // Fallback to extracting from URI
        if (!string.IsNullOrEmpty(endpoint.Uri))
        {
            var uriPart = endpoint.Uri.Split('/').Last();
            if (uriPart.Contains('.'))
            {
                var parts = uriPart.Split('.');
                if (parts.Length > 1)
                {
                    return string.Join(".", parts.TakeLast(2));
                }
                return parts.Last();
            }
            return uriPart;
        }

        return "Unknown";
    }

    private string ExtractTransportFromUri(string uri)
    {
        if (uri.StartsWith("azureservicebus://")) return "Azure Service Bus";
        if (uri.StartsWith("local://")) return "Local";
        if (uri.StartsWith("asb://")) return "Azure Service Bus";
        if (uri.StartsWith("tcp://")) return "TCP";
        if (uri.StartsWith("dbcontrol://")) return "Database";

        return "Unknown";
    }

    private string NormalizeEndpointName(string name)
    {
        return name.Replace("local://", "")
                   .Replace("azureservicebus://topic:", "")
                   .Replace("/", "")
                   .Trim();
    }

    private string ExtractQueueNameFromDestination(string destination)
    {
        if (string.IsNullOrEmpty(destination)) return string.Empty;

        // Handle asb://queue/queuename format
        if (destination.StartsWith("asb://queue/"))
        {
            return destination.Substring("asb://queue/".Length);
        }

        // Handle local://queuename format
        if (destination.StartsWith("local://"))
        {
            return destination.Substring("local://".Length);
        }

        return string.Empty;
    }

    private string ExtractQueueNameFromUri(string uri)
    {
        if (string.IsNullOrEmpty(uri)) return string.Empty;

        // Handle asb://queue/queuename format
        if (uri.StartsWith("asb://queue/"))
        {
            return uri.Substring("asb://queue/".Length);
        }

        // Handle local://queuename format
        if (uri.StartsWith("local://"))
        {
            return uri.Substring("local://".Length);
        }

        return string.Empty;
    }

    private string ExtractTransport(string destination)
    {
        if (destination.StartsWith("local://")) return "Local";
        if (destination.StartsWith("asb://")) return "Azure Service Bus";
        if (destination.StartsWith("tcp://")) return "TCP";
        if (destination.StartsWith("dbcontrol://")) return "Database";

        return "Unknown";
    }

    public Task ClearAllDataAsync()
    {
        _services.Clear();
        return Task.CompletedTask;
    }

    private List<ServiceMessage> BuildInboundMessages(ServiceReport serviceReport)
    {
        var messages = new List<ServiceMessage>();

        // Convert incoming routes to inbound messages
        foreach (var route in serviceReport.MessageRoutes)
        {
            // Filter out asb://topic/ endpoints
            if (route.Destination.StartsWith("asb://topic/"))
                continue;

            var targetService = DetermineTargetServiceFromRoute(route);

            messages.Add(new ServiceMessage
            {
                MessageType = route.MessageType,
                SourceService = DetermineSourceServiceFromRoute(route),
                TargetService = serviceReport.ServiceName,
                Transport = ExtractTransport(route.Destination),
                EndpointName = route.Destination,
                Direction = "Inbound"
            });
        }

        return messages;
    }

    private List<ServiceMessage> BuildOutboundMessages(ServiceReport serviceReport)
    {
        var messages = new List<ServiceMessage>();

        // Convert outgoing endpoints to outbound messages
        foreach (var endpoint in serviceReport.SendingEndpoints)
        {
            // Filter out asb://topic/ endpoints
            if (endpoint.Uri.StartsWith("asb://topic/"))
                continue;

            var targetService = DetermineTargetServiceFromEndpoint(endpoint);

            messages.Add(new ServiceMessage
            {
                MessageType = endpoint.Name,
                SourceService = serviceReport.ServiceName,
                TargetService = targetService,
                Transport = ExtractTransportFromUri(endpoint.Uri),
                EndpointName = endpoint.Uri,
                Direction = "Outbound"
            });
        }

        return messages;
    }

    private string DetermineSourceServiceFromRoute(MessageRoute route)
    {
        // Find which service sends to this queue by matching endpoint URIs
        var queueName = ExtractQueueNameFromDestination(route.Destination);
        if (string.IsNullOrEmpty(queueName)) return "External";

        foreach (var service in _services.Values)
        {
            if (service.OutgoingEndpoints.Any(e =>
                ExtractQueueNameFromUri(e.Uri).Equals(queueName, StringComparison.OrdinalIgnoreCase)))
            {
                return service.Name;
            }
        }

        return "External";
    }

    private string DetermineTargetServiceFromRoute(MessageRoute route)
    {
        // The target is the service receiving this message (already handled in calling code)
        return "";
    }

    private string DetermineTargetServiceFromEndpoint(SendingEndpoint endpoint)
    {
        // Find which service receives this message by matching queue names
        var queueName = ExtractQueueNameFromUri(endpoint.Uri);
        if (string.IsNullOrEmpty(queueName)) return "External";

        foreach (var service in _services.Values)
        {
            if (service.IncomingRoutes.Any(r =>
                ExtractQueueNameFromDestination(r.Destination).Equals(queueName, StringComparison.OrdinalIgnoreCase)))
            {
                return service.Name;
            }
        }

        return "External";
    }
}