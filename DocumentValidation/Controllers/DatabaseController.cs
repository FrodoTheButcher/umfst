using DocumentValidation.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("database")]
public class DatabaseController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet("connectivity")]
    public async Task<IActionResult> CheckConnectivity(CancellationToken cancellationToken)
    {
        try
        {
            var isConnected = await dbContext.Database.CanConnectAsync(cancellationToken);

            return isConnected
                ? Ok(new { status = "connected" })
                : StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "disconnected" });
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "disconnected" });
        }
    }
}
