using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Services.Scrapers;

namespace SailNexus.Controllers.Scrapers;

[ApiController]
[Route("api/scrapers/concurrency")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ScraperConcurrencyController : ControllerBase
{
    private readonly IScraperConcurrencyGate _gate;

    public ScraperConcurrencyController(IScraperConcurrencyGate gate) => _gate = gate;

    [HttpGet("status")]
    public IActionResult GetStatus() => Ok(new
    {
        maxPermits = _gate.MaxPermits,
        availablePermits = _gate.AvailablePermits,
        inUseCount = _gate.InUseCount,
    });
}
