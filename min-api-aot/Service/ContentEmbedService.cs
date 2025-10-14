using System.Threading.Channels;

namespace min_api_aot;

public record ContentEmbed();

public class ContentEmbedService(
	Channel<ContentEmbed> channel
) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (await channel.Reader.WaitToReadAsync(ct))
		{
			var request = await channel.Reader.WaitToReadAsync(ct);
		}
		
// 		var data = """
// 		           {
// 		           	"content": {
// 		           		"parts": [
// 		           			{
// 		           				"text": "<Content from document>"
// 		           			}
// 		           		]
// 		           	},
// 		           	"embedding_config": {
// 		           		"output_dimensionality": 3072
// 		           	}
// 		           }
// 		           """;

// 		// var dataRecordSerialized = JsonSerializer.Serialize(dataRecord, AppJsonSerializerContext.Default.EmbeddingRequestBody, new JsonSerializerOptions
// 		// {
// 		// 	PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
// 		// });
//
// 		// response.ContentType = "application/json";
// 		// return Results.Ok(dataRecordSerialized);
//
// 		return Results.Json(dataRecord, AppJsonSerializerContext.Default);
// 		// return Results.Content(dataRecordSerialized, "application/json");
// 		// return dataRecord;
//
// 		// var part = new ContentPart("text", "<Content from document>");
// 		// var data = new EmbeddingRequest("")
//
// 		var client = new HttpClient();
// 		var uri = new Uri("https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:embedContent");
// 		var req = new HttpRequestMessage
// 		{
// 			Method = HttpMethod.Post,
// 			RequestUri = uri,
// 		};
// 		// new StringContent()
//
// 		req.Headers.Add("x-goog-api-key", "<API KEY>");
// 		// req.Headers.Add("Content-Type", "application/json");
// 		req.Content = new StringContent(data, new MediaTypeHeaderValue("application/json"));
// 		// req.Content = new StringContent(data);
//
// 		using var _res = await client.SendAsync(req, ct);
// 		// var body = await _res.Content.ReadAsStringAsync(ct);
// 		var body = await _res.Content.ReadFromJsonAsync<EmbeddingData>(AppJsonSerializerContext.Default.EmbeddingData,
// 			ct);
// 		Console.WriteLine(_res.StatusCode);
//
// 		if (body is null)
// 		{
// 			return Results.Ok();
// 		}
//
// 		Console.WriteLine(body);
// 		Console.WriteLine(body.embedding.values.Length);
// 	}
//
// 	// await channel.Writer.WriteAsync(new FileProcessChannel("File name"));
//
// 	return Results.Ok();
	}
}