using System.Text;
using System.Text.Json;
using WolverineMap.Cli.Models;

namespace WolverineMap.Cli.Services;

public class ApiClient
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;

    public ApiClient(string baseUrl = "http://localhost:5073")
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task<bool> ReportServiceAsync(ServiceReport serviceReport)
    {
        var json = JsonSerializer.Serialize(serviceReport, _jsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync("/api/services/report", content);

        if (response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Successfully reported service: {serviceReport.ServiceName}");
            return true;
        }

        var error = await response.Content.ReadAsStringAsync();
        Console.WriteLine($"Failed to report service: {response.StatusCode} - {error}");
        return false;
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
    }
}