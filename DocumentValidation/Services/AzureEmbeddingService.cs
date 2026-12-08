using System.Text;
using System.Text.Json;

namespace DocumentValidation.Services;

public sealed class AzureEmbeddingService(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory)
{
    public async Task<float[]> CreateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken)
    {
        var embeddings = await CreateEmbeddingsAsync([text], cancellationToken);
        return embeddings[0];
    }

    public async Task<IReadOnlyList<float[]>> CreateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
        {
            return [];
        }

        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/');
        var deployment = configuration["AzureOpenAI:EmbeddingDeployment"];
        var apiVersion = configuration["AzureOpenAI:ApiVersion"] ?? "2024-02-01";
        var apiKey = configuration["AzureOpenAI:ApiKey"];

        if (string.IsNullOrWhiteSpace(endpoint) ||
            string.IsNullOrWhiteSpace(deployment) ||
            string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Azure OpenAI embedding configuration is incomplete.");
        }

        var url = $"{endpoint}/openai/deployments/{Uri.EscapeDataString(deployment)}/embeddings?api-version={Uri.EscapeDataString(apiVersion)}";
        var payload = JsonSerializer.Serialize(new { input = texts });

        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
            request.Headers.Add("api-key", apiKey);

            using var response = await httpClientFactory.CreateClient().SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                using var json = JsonDocument.Parse(responseBody);
                return json.RootElement
                    .GetProperty("data")
                    .EnumerateArray()
                    .OrderBy(item => item.GetProperty("index").GetInt32())
                    .Select(item => item
                        .GetProperty("embedding")
                        .EnumerateArray()
                        .Select(value => value.GetSingle())
                        .ToArray())
                    .ToArray();
            }

            if ((int)response.StatusCode != 429 || attempt == 3)
            {
                throw new InvalidOperationException(
                    $"Azure OpenAI embedding request failed with {(int)response.StatusCode}: {responseBody}");
            }

            await Task.Delay(TimeSpan.FromSeconds(2 * (attempt + 1)), cancellationToken);
        }

        throw new InvalidOperationException("Azure OpenAI embedding request failed after retries.");
    }
}
