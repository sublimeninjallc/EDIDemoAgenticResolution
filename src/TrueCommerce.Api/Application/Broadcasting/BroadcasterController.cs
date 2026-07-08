using Microsoft.AspNetCore.Mvc;

namespace TrueCommerce.Api.Application.Broadcasting;

/// <summary>
/// Control event broadcaster for synthetic event generation and testing
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class BroadcasterController : ControllerBase
{
    private readonly IEventBroadcaster _broadcaster;

    public BroadcasterController(IEventBroadcaster broadcaster)
    {
        _broadcaster = broadcaster;
    }

    /// <summary>
    /// Start the event broadcaster
    /// </summary>
    [HttpPost("start")]
    public async Task<IActionResult> Start(CancellationToken cancellationToken)
    {
        await _broadcaster.StartAsync(cancellationToken);
        return Ok(new { message = "Broadcaster started", running = _broadcaster.IsRunning });
    }

    /// <summary>
    /// Stop the event broadcaster
    /// </summary>
    [HttpPost("stop")]
    public async Task<IActionResult> Stop(CancellationToken cancellationToken)
    {
        await _broadcaster.StopAsync(cancellationToken);
        return Ok(new { message = "Broadcaster stopped", running = _broadcaster.IsRunning });
    }

    /// <summary>
    /// Get broadcaster status
    /// </summary>
    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        return Ok(new
        {
            running = _broadcaster.IsRunning,
            eventCount = _broadcaster.GetEventCount()
        });
    }

    /// <summary>
    /// Set interval between synthetic events (milliseconds)
    /// </summary>
    [HttpPost("interval")]
    public IActionResult SetInterval([FromQuery] int intervalMs)
    {
        if (intervalMs < 100 || intervalMs > 60000)
            return BadRequest(new { error = "Interval must be between 100ms and 60000ms" });

        _broadcaster.SetEventIntervalMs(intervalMs);
        return Ok(new { message = $"Interval set to {intervalMs}ms" });
    }
}
