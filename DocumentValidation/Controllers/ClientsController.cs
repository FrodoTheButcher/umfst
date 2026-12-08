using System.Text.Json;
using DocumentValidation.Data;
using DocumentValidation.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("clients")]
public class ClientsController(AppDbContext dbContext) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateClientRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ClientId <= 0 ||
            string.IsNullOrWhiteSpace(request.ClientTenant) ||
            string.IsNullOrWhiteSpace(request.ClientPassword) ||
            string.IsNullOrWhiteSpace(request.ClientName))
        {
            return BadRequest(new
            {
                error = "ClientId, clientTenant, clientPassword, and clientName are required."
            });
        }

        if (await dbContext.Clients.AnyAsync(
                client => client.ClientId == request.ClientId,
                cancellationToken))
        {
            return Conflict(new { error = "A client with this ID already exists." });
        }

        var client = new Client
        {
            ClientId = request.ClientId,
            ClientTenant = request.ClientTenant,
            ClientPassword = request.ClientPassword,
            ClientName = request.ClientName,
            ClientPolicies = JsonDocument.Parse("[]")
        };

        dbContext.Clients.Add(client);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Created($"/clients/{client.ClientId}", new
        {
            clientId = client.ClientId,
            clientTenant = client.ClientTenant,
            clientName = client.ClientName
        });
    }
}

public sealed record CreateClientRequest(
    long ClientId,
    string ClientTenant,
    string ClientPassword,
    string ClientName);
