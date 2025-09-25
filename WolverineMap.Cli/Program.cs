using WolverineMap.Cli.Services;

if (args.Length < 2)
{
    Console.WriteLine("Usage: WolverineMap <service-path> <service-name> [api-url]");
    Console.WriteLine("Example: WolverineMap C:\\Source\\Rating\\src\\service\\Rating.Service Rating.Service http://localhost:5073");
    return 1;
}

var servicePath = args[0];
var serviceName = args[1];
var apiUrl = args.Length > 2 ? args[2] : "http://localhost:5073";

if (!Directory.Exists(servicePath))
{
    Console.WriteLine($"Error: Service path does not exist: {servicePath}");
    return 1;
}

Console.WriteLine($"Collecting Wolverine data for service: {serviceName}");
Console.WriteLine($"Service path: {servicePath}");
Console.WriteLine($"API URL: {apiUrl}");

var collector = new WolverineDataCollector();
var apiClient = new ApiClient(apiUrl);

try
{
    var serviceReport = await collector.CollectServiceDataAsync(servicePath, serviceName);

    Console.WriteLine($"Collected {serviceReport.MessageRoutes.Count} message routes");
    Console.WriteLine($"Collected {serviceReport.SendingEndpoints.Count} sending endpoints");

    var success = await apiClient.ReportServiceAsync(serviceReport);

    if (success)
    {
        Console.WriteLine("Service data successfully submitted to mapping API");
        return 0;
    }
    else
    {
        Console.WriteLine("Failed to submit service data to mapping API");
        return 1;
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    return 1;
}
finally
{
    apiClient.Dispose();
}
