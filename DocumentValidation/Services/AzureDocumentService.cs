using System.Text;
using System.Text.Json;

namespace DocumentValidation.Services;

public sealed class AzureDocumentService(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory)
{
    public async Task<IReadOnlyList<string>> ExtractFactsAsync(
        byte[] pdfBytes,
        string fileName,
        CancellationToken cancellationToken)
    {
        var fileData = $"data:application/pdf;base64,{Convert.ToBase64String(pdfBytes)}";
        var payload = new
        {
            model = GetDeployment(),
            input = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new { type = "input_file", filename = fileName, file_data = fileData },
                        new
                        {
                            type = "input_text",
                            text = "Convert this PDF into JSON facts useful for policy compliance checking. Preserve exact statements, obligations, restrictions, values, dates, and exceptions. Return an object with a facts array of strings."
                        }
                    }
                }
            },
            text = JsonSchemaFormat("document_facts", new
            {
                type = "object",
                properties = new
                {
                    facts = new
                    {
                        type = "array",
                        items = new { type = "string" }
                    }
                },
                required = new[] { "facts" },
                additionalProperties = false
            })
        };

        using var responseJson = await SendResponsesRequestAsync(payload, cancellationToken);
        var outputText = GetOutputText(responseJson.RootElement)
            ?? throw new InvalidOperationException("Azure OpenAI returned no document facts.");
        using var factsJson = JsonDocument.Parse(outputText);

        if (!factsJson.RootElement.TryGetProperty("facts", out var facts) ||
            facts.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Azure OpenAI returned an invalid document facts object.");
        }

        return facts.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Cast<string>()
            .ToArray();
    }

    public async Task<IReadOnlyList<PolicyEvaluation>> EvaluatePoliciesAsync(
        IReadOnlyDictionary<string, IReadOnlyList<string>> policies,
        CancellationToken cancellationToken)
    {
        var policyContext = policies.Select(item => new
        {
            policy = item.Key,
            relevantFacts = item.Value.Count == 0
                ? new[] { "No relevant evidence was found in the document." }
                : item.Value.ToArray()
        });

        var payload = new
        {
            model = GetDeployment(),
            input = new[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_text",
                            text = $"Evaluate every policy in this JSON input against its relevant document facts. A failure means the document clearly violates, contradicts, or lacks required evidence for the policy. Return failed=true only when there is a clear failure. Return one evaluation for every policy.\n\n{JsonSerializer.Serialize(policyContext)}"
                        }
                    }
                }
            },
            text = JsonSchemaFormat("policy_evaluations", new
            {
                type = "object",
                properties = new
                {
                    evaluations = new
                    {
                        type = "array",
                        items = new
                        {
                            type = "object",
                            properties = new
                            {
                                policy = new { type = "string" },
                                failed = new { type = "boolean" },
                                reason = new { type = "string" }
                            },
                            required = new[] { "policy", "failed", "reason" },
                            additionalProperties = false
                        }
                    }
                },
                required = new[] { "evaluations" },
                additionalProperties = false
            })
        };

        using var responseJson = await SendResponsesRequestAsync(payload, cancellationToken);
        var outputText = GetOutputText(responseJson.RootElement)
            ?? throw new InvalidOperationException("Azure OpenAI returned no policy evaluations.");
        using var evaluationJson = JsonDocument.Parse(outputText);
        var root = evaluationJson.RootElement;

        if (!root.TryGetProperty("evaluations", out var evaluations) ||
            evaluations.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Azure OpenAI returned an invalid policy evaluations object.");
        }

        return evaluations.EnumerateArray()
            .Select(item => new PolicyEvaluation(
                item.GetProperty("policy").GetString() ?? string.Empty,
                item.GetProperty("failed").GetBoolean(),
                item.GetProperty("reason").GetString() ?? string.Empty))
            .ToArray();
    }

    private string GetDeployment() =>
        configuration["AzureOpenAI:ExtractionDeployment"]
        ?? throw new InvalidOperationException("Azure OpenAI extraction deployment is missing.");

    private async Task<JsonDocument> SendResponsesRequestAsync(
        object payload,
        CancellationToken cancellationToken)
    {
        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/');
        var apiKey = configuration["AzureOpenAI:ApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Azure OpenAI document configuration is incomplete.");
        }

        var json = JsonSerializer.Serialize(payload);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"{endpoint}/openai/v1/responses")
            {
                Content = content
            };
            request.Headers.Add("api-key", apiKey);

            using var response = await httpClientFactory.CreateClient().SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return JsonDocument.Parse(responseBody);
            }

            if ((int)response.StatusCode != 429 || attempt == 3)
            {
                throw new InvalidOperationException(
                    $"Azure OpenAI document request failed with {(int)response.StatusCode}: {responseBody}");
            }

            await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), cancellationToken);
        }

        throw new InvalidOperationException("Azure OpenAI document request failed after retries.");
    }

    private static object JsonSchemaFormat(string name, object schema) => new
    {
        format = new
        {
            type = "json_schema",
            name,
            strict = true,
            schema
        }
    };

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

public sealed record PolicyEvaluation(string Policy, bool Failed, string Reason);
