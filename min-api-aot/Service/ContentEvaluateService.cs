using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Qdrant.Client;

namespace min_api_aot;

public record ContentEvaluate();

public class ContentEvaluateService(
	Channel<ContentEvaluate> channel
) : BackgroundService
{

	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (await channel.Reader.WaitToReadAsync(ct))
		{
			var request = await channel.Reader.ReadAsync(ct);
		}
	}
}