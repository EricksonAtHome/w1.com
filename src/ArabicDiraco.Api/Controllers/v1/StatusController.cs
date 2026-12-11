using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/status")]
[Produces("application/json")]
public class StatusController : ControllerBase
{
    [HttpGet]
    public IActionResult GetStatus()
    {
        var services = new Dictionary<string, string>
        {
            ["api"] = "operational",
            ["auth"] = "operational",
            ["content_delivery"] = "operational",
            ["media_processing"] = "operational",
            ["webhooks"] = "operational",
            ["analytics"] = "operational"
        };

        var response = new ApiStatusDto(
            Status: "operational",
            Version: "1.0.0",
            TimestampUtc: DateTime.UtcNow,
            Services: services
        );

        return Ok(response);
    }
}
