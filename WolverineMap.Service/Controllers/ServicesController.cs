using Microsoft.AspNetCore.Mvc;
using WolverineMap.Service.Models;
using WolverineMap.Service.Services;

namespace WolverineMap.Service.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ServicesController : ControllerBase
{
    private readonly IServiceMapRepository _repository;

    public ServicesController(IServiceMapRepository repository)
    {
        _repository = repository;
    }

    [HttpPost("report")]
    public async Task<IActionResult> ReportService([FromBody] ServiceReport serviceReport)
    {
        if (string.IsNullOrWhiteSpace(serviceReport.ServiceName))
        {
            return BadRequest("ServiceName is required");
        }

        await _repository.ReportServiceAsync(serviceReport);

        return Ok(new { message = "Service report received successfully" });
    }

    [HttpGet]
    public async Task<ActionResult<List<ServiceInfo>>> GetAllServices()
    {
        var services = await _repository.GetAllServicesAsync();
        return Ok(services);
    }

    [HttpGet("{name}")]
    public async Task<ActionResult<ServiceInfo>> GetService(string name)
    {
        var service = await _repository.GetServiceAsync(name);

        if (service == null)
        {
            return NotFound($"Service '{name}' not found");
        }

        return Ok(service);
    }

    [HttpGet("map")]
    [Route("/api/map")]
    public async Task<ActionResult<ServiceMap>> GetServiceMap()
    {
        var serviceMap = await _repository.GetServiceMapAsync();
        return Ok(serviceMap);
    }

    [HttpDelete("reset")]
    public async Task<IActionResult> ResetAllData()
    {
        await _repository.ClearAllDataAsync();
        return Ok(new { message = "All service data has been reset" });
    }
}