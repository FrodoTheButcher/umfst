using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace DocumentValidation.Controllers;

[ApiController]
[Route("policy-validator")]
public class PolicyValidatorController(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory) : ControllerBase
{
    private const long MaximumPdfSize = 50 * 1024 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumPdfSize)]
    public async Task<IActionResult> Extract(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { error = "A PDF file is required." });
        }

        if (file.Length > MaximumPdfSize)
        {
            return BadRequest(new { error = "The PDF file must be 50 MB or smaller." });
        }

        if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "The uploaded file must be a PDF." });
        }

        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/');
        var deployment = configuration["AzureOpenAI:ExtractionDeployment"];
        var apiKey = configuration["AzureOpenAI:ApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) ||
            string.IsNullOrWhiteSpace(deployment) ||
            string.IsNullOrWhiteSpace(apiKey))
        {
            return Problem(
                detail: "Azure OpenAI document extraction configuration is incomplete.",
                statusCode: StatusCodes.Status500InternalServerError);
        }

        await using var stream = file.OpenReadStream();
        using var memoryStream = new MemoryStream();
        await stream.CopyToAsync(memoryStream, cancellationToken);
        var fileData = $"data:application/pdf;base64,{Convert.ToBase64String(memoryStream.ToArray())}";

        var payload = new
        {
            model = deployment,
            input = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_file",
                            filename = Path.GetFileName(file.FileName),
                            file_data = fileData
                        },
                        new
                        {
                            type = "input_text",
                            text = "Extract all policies, rules, restrictions, obligations, and requirements from this PDF. Return them in a JSON object with one property named policies, whose value is an array of concise policy strings. Do not include markdown or explanations. If no policies are found, return an empty policies array."
                        }
                    }
                }
            },
            text = new
            {
                format = new
                {
                    type = "json_schema",
                    name = "policy_extraction",
                    strict = true,
                    schema = new
                    {
                        type = "object",
                        properties = new
                        {
                            policies = new
                            {
                                type = "array",
                                items = new { type = "string" }
                            }
                        },
                        required = new[] { "policies" },
                        additionalProperties = false
                    }
                }
            }
        };

        var requestJson = JsonSerializer.Serialize(payload);
        using var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{endpoint}/openai/v1/responses")
        {
            Content = content
        };
        request.Headers.Add("api-key", apiKey);

        var client = httpClientFactory.CreateClient();
        using var response = await client.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return StatusCode((int)response.StatusCode, new
            {
                error = "Azure OpenAI document extraction failed.",
                details = responseBody
            });
        }

        using var responseJson = JsonDocument.Parse(responseBody);
        var outputText = GetOutputText(responseJson.RootElement);

        if (string.IsNullOrWhiteSpace(outputText))
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                error = "Azure OpenAI returned no extractable JSON output."
            });
        }

        try
        {
            using var extractedJson = JsonDocument.Parse(outputText);
            if (extractedJson.RootElement.ValueKind != JsonValueKind.Object ||
                !extractedJson.RootElement.TryGetProperty("policies", out var policies) ||
                policies.ValueKind != JsonValueKind.Array)
            {
                return StatusCode(StatusCodes.Status502BadGateway, new
                {
                    error = "Azure OpenAI returned an invalid policy list."
                });
            }

            return Content(policies.GetRawText(), "application/json");
        }
        catch (JsonException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                error = "Azure OpenAI returned invalid JSON.",
                details = outputText
            });
        }
    }

    private static string? GetOutputText(JsonElement response)
    {
        if (response.TryGetProperty("output_text", out var outputText) &&
            outputText.ValueKind == JsonValueKind.String)
        {
            return outputText.GetString();
        }

        if (!response.TryGetProperty("output", out var output) ||
            output.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var outputItem in output.EnumerateArray())
        {
            if (!outputItem.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var contentItem in content.EnumerateArray())
            {
                if (contentItem.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.String)
                {
                    return text.GetString();
                }
            }
        }

        return null;
    }
}
