using System.Text.Json;

namespace DocumentValidation.Models;

public class Client
{
    public const int EmbeddingDimensions = 1536;

    public string ClientTenant { get; set; } = string.Empty;
    public string ClientPassword { get; set; } = string.Empty;
    public long ClientId { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public JsonDocument? ClientPolicies { get; set; }
}
