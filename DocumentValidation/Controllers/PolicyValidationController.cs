using System.Globalization;
using System.Text.Json;
using DocumentValidation.Data;
using DocumentValidation.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("policy-validator")]
public class PolicyValidationController(
    AppDbContext dbContext,
    AzureEmbeddingService embeddingService,
    AzureDocumentService documentService) : ControllerBase
{
    private const long MaximumPdfSize = 50 * 1024 * 1024;

    [HttpPost("check")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumPdfSize)]
    public async Task<IActionResult> Check(
        [FromForm] long clientId,
        [FromForm] string clientPassword,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (clientId <= 0 || string.IsNullOrWhiteSpace(clientPassword))
        {
            return BadRequest(new { error = "ClientId and clientPassword are required." });
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "A PDF file is required." });
        }

        if (file.Length > MaximumPdfSize ||
            (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase)))
        {
            return BadRequest(new { error = "The uploaded file must be a PDF no larger than 50 MB." });
        }

        var clientExists = await dbContext.Clients.AnyAsync(
            client => client.ClientId == clientId && client.ClientPassword == clientPassword,
            cancellationToken);

        if (!clientExists)
        {
            return Unauthorized(new { error = "Invalid client credentials." });
        }

        try
        {
            await using var stream = file.OpenReadStream();
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream, cancellationToken);

            var facts = await documentService.ExtractFactsAsync(
                memoryStream.ToArray(),
                Path.GetFileName(file.FileName),
                cancellationToken);

            var allPolicies = await GetPoliciesAsync(clientId, cancellationToken);
            var policyFacts = allPolicies.ToDictionary(
                policy => policy,
                _ => new List<string>(),
                StringComparer.Ordinal);
            var factEmbeddings = await embeddingService.CreateEmbeddingsAsync(facts, cancellationToken);

            foreach (var (fact, factEmbedding) in facts.Zip(factEmbeddings))
            {
                var matches = await FindSimilarPoliciesAsync(clientId, factEmbedding, cancellationToken);

                foreach (var match in matches)
                {
                    if (policyFacts.TryGetValue(match.Policy, out var matchingFacts) &&
                        !matchingFacts.Contains(fact, StringComparer.Ordinal))
                    {
                        matchingFacts.Add(fact);
                    }
                }
            }

            var evaluations = await documentService.EvaluatePoliciesAsync(
                policyFacts.ToDictionary(item => item.Key, item => (IReadOnlyList<string>)item.Value),
                cancellationToken);
            var failures = evaluations
                .Where(evaluation => evaluation.Failed)
                .Select(evaluation => new { policy = evaluation.Policy, reason = evaluation.Reason })
                .ToArray();

            return Ok(failures);
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                error = exception.Message
            });
        }
    }

    private async Task<List<string>> GetPoliciesAsync(
        long clientId,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(
            """
            SELECT item->>'policy'
            FROM client, jsonb_array_elements(client_policies) AS item
            WHERE client_id = @client_id
              AND item->>'policy' IS NOT NULL;
            """,
            clientId);

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        command.Connection = connection;
        var policies = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            policies.Add(reader.GetString(0));
        }

        return policies;
    }

    private async Task<List<PolicyMatch>> FindSimilarPoliciesAsync(
        long clientId,
        float[] embedding,
        CancellationToken cancellationToken)
    {
        await using var command = CreateCommand(
            """
            SELECT item->>'policy' AS policy,
                   (item->'embedding')::text::vector <=> CAST(@embedding AS vector) AS distance
            FROM client, jsonb_array_elements(client_policies) AS item
            WHERE client_id = @client_id
              AND item->>'policy' IS NOT NULL
              AND item->'embedding' IS NOT NULL
            ORDER BY distance
            LIMIT 5;
            """,
            clientId);
        command.Parameters.AddWithValue("embedding", ToVectorLiteral(embedding));

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        command.Connection = connection;
        var matches = new List<PolicyMatch>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            matches.Add(new PolicyMatch(reader.GetString(0), reader.GetDouble(1)));
        }

        return matches;
    }

    private static NpgsqlCommand CreateCommand(string sql, long clientId)
    {
        var command = new NpgsqlCommand(sql);
        command.Parameters.AddWithValue("client_id", clientId);
        return command;
    }

    private static string ToVectorLiteral(IEnumerable<float> embedding) =>
        $"[{string.Join(',', embedding.Select(value => value.ToString("R", CultureInfo.InvariantCulture)))}]";

    private sealed record PolicyMatch(string Policy, double Distance);
}
