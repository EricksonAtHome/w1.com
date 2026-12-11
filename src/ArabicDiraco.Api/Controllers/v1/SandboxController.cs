using Microsoft.AspNetCore.Mvc;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Api.Controllers.v1;

[ApiController]
[Route("api/v1/sandbox")]
[Produces("application/json")]
public class SandboxController : ControllerBase
{
    private readonly ISandboxService _sandboxService;

    public SandboxController(ISandboxService sandboxService)
    {
        _sandboxService = sandboxService;
    }

    /// <summary>
    /// Creates a dedicated developer test user inside the sandbox environment.
    /// </summary>
    [HttpPost("test-users")]
    public async Task<IActionResult> CreateTestUser([FromBody] SandboxTestUserRequest request, CancellationToken ct)
    {
        var response = await _sandboxService.CreateTestUserAsync(request, ct);
        return Ok(response);
    }
}
