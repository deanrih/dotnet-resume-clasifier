using Qdrant.Client;
using Qdrant.Client.Grpc;

namespace min_api_aot;

public class QdrantCollectionCheckService(QdrantClient client) : BackgroundService
{
	public const string CollectionName = "embedding";

	public override async Task StartAsync(CancellationToken ct)
	{
		await base.StartAsync(ct);

		if (!await client.CollectionExistsAsync(CollectionName, ct))
		{
			await client.CreateCollectionAsync(CollectionName, new VectorParams
			{
				Distance = Distance.Cosine,
				Size = 3072,
			}, cancellationToken: ct);
		}
	}

	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested)
		{
			await Task.Delay(TimeSpan.FromSeconds(10), ct);
		}
	}
}