using System.Text.Json.Serialization;

namespace min_api_aot;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(IFormFile))]
[JsonSerializable(typeof(Document))]
internal partial class AppJsonSerializerContext : JsonSerializerContext
{
}