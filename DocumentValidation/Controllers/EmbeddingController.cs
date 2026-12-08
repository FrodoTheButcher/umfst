using System.Text.Json;
using DocumentValidation.Services;
using Microsoft.AspNetCore.Mvc;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("embedding")]
public class EmbeddingController(
    AzureEmbeddingService embeddingService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> CreateEmbedding(
        [FromBody] EmbeddingRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new { error = "Text is required." });
        }

        float[] vector;
        try
        {
            vector = await embeddingService.CreateEmbeddingAsync(request.Text, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status502BadGateway);
        }

        return Ok(new
        {
            text = request.Text,
            embedding = vector.Take(5).ToArray(),
            returnedDimensions = 5,
            sourceDimensions = vector.Length
        });
    }
}

public sealed record EmbeddingRequest(string Text);
