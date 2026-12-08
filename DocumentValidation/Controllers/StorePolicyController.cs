using System.Text.Json;
using System.Text.Json.Serialization;
using DocumentValidation.Data;
using DocumentValidation.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("store-policy")]
public class StorePolicyController(
    AppDbContext dbContext,
    AzureEmbeddingService embeddingService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Store(
        [FromBody] StorePolicyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ClientId <= 0 || string.IsNullOrWhiteSpace(request.ClientPassword))
        {
            return BadRequest(new { error = "ClientId and clientPassword are required." });
        }

        if (request.Policies is null || request.Policies.Count == 0)
        {
            return BadRequest(new { error = "At least one policy is required." });
        }

        var client = await dbContext.Clients
            .SingleOrDefaultAsync(
                item => item.ClientId == request.ClientId &&
                        item.ClientPassword == request.ClientPassword,
                cancellationToken);

        if (client is null)
        {
            return Unauthorized(new { error = "Invalid client credentials." });
        }

        var policies = request.Policies
            .Where(policy => !string.IsNullOrWhiteSpace(policy))
            .ToArray();

        if (policies.Length == 0)
        {
            return BadRequest(new { error = "At least one non-empty policy is required." });
        }

        var embeddings = await embeddingService.CreateEmbeddingsAsync(policies, cancellationToken);
        var storedPolicies = policies
            .Zip(embeddings, (policy, embedding) => new StoredPolicy(policy, embedding))
            .ToList();

        client.ClientPolicies = JsonDocument.Parse(JsonSerializer.Serialize(storedPolicies));
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(storedPolicies.Select(item => item.Policy).ToArray());
    }
}

public sealed record StorePolicyRequest(
    long ClientId,
    string ClientPassword,
    List<string> Policies);

public sealed record StoredPolicy(
    [property: JsonPropertyName("policy")]
    string Policy,
    [property: JsonPropertyName("embedding")]
    float[] Embedding);
