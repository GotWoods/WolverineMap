using WolverineMap.Service.Models;

namespace WolverineMap.Service.Services;

public interface IServiceMapRepository
{
    Task ReportServiceAsync(ServiceReport serviceReport);
    Task<List<ServiceInfo>> GetAllServicesAsync();
    Task<ServiceInfo?> GetServiceAsync(string serviceName);
    Task<ServiceMap> GetServiceMapAsync();
    Task ClearAllDataAsync();
}