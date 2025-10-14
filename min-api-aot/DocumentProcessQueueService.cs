using System.Threading.Channels;
using Dapper;
using Microsoft.Data.Sqlite;

namespace min_api_aot;

public record DocumentProcessQueue();

public class DocumentProcessQueueService(
	Channel<DocumentProcessQueue> channel,
	SqliteConnection db,
	Channel<ContentEmbed> contentEmbedChannel,
	Channel<ContentEvaluate> contentEvaluateChannel,
	Channel<ContentExtract> contentExtractChannel
) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (await channel.Reader.WaitToReadAsync(ct))
		{
			var _ = await channel.Reader.ReadAsync(ct);

			var result = await db.QueryAsync(
				"""
				select
					id,
					status
				from "document"
				where
				    lower(status) like '%ed'
				and
				    lower(status) is not 'evaluated'
				order by id
				limit 10
				"""
			);

			var resultList = result.ToList();

			if (resultList.Count == 0)
			{
				Console.WriteLine("[DocumentProcessQueue] No documents eligible for processing, skipping");
				continue;
			}

			var query =
				"""
				update "document"
				set
					status = @status,
					handled_time = @handledTime
				where
					id = @id
				""";

			await db.OpenAsync(ct);
			var tx = db.BeginTransaction();

			var handledTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			var channelRequests = new List<Func<Task>>();

			foreach (var document in resultList)
			{
				var id = (int)document["id"];
				var status = (string)document["status"];

				var targetStatus = String.Empty;
				var targetRequest = (Func<Task>)null;
				switch (status.ToLower())
				{
					case "uploaded":
						targetStatus = "extracting";
						targetRequest = () => contentExtractChannel.Writer.WriteAsync(new ContentExtract(1), ct).AsTask();
						break;
					case "extracted":
						targetStatus = "embedding";
						targetRequest = () => contentEmbedChannel.Writer.WriteAsync(new ContentEmbed(), ct).AsTask();
						break;
					case "embedded":
						targetStatus = "evaluating";
						targetRequest = () => contentEvaluateChannel.Writer.WriteAsync(new ContentEvaluate(), ct).AsTask();
						break;
				}

				if (string.IsNullOrWhiteSpace(targetStatus) || targetRequest is null)
				{
					continue;
				}

				channelRequests.Add(targetRequest);
				await db.ExecuteAsync(query, new { status = targetStatus, handledTime, id }, tx);

				// var (targetStatuss, channelRequest) = status.ToLower() switch
				// {
				// 	"uploaded" => (
				// 		"extracting",
				// 		() => { return contentExtractChannel.Writer.WriteAsync(new ContentExtract(1), ct).AsTask(); }
				// 	),
				// 	"extracted" => ("embedding",
				// 		() => { return contentEmbedChannel.Writer.WriteAsync(new ContentEmbed(), ct).AsTask(); }),
				// 	"embedded" => ("evaluating",
				// 			() => { return contentEvaluateChannel.Writer.WriteAsync(new ContentEvaluate(), ct).AsTask(); }
				// 		),
				// 	_ => throw new ArgumentOutOfRangeException(
				// 		$"Something is very wrong, status [{status}] not recognized")
				// };

				// channelRequests.Add(channelRequest);
				//
				// await db.ExecuteAsync(query, new { status = targetStatus, handledTime, id }, tx);
			}

			await tx.CommitAsync(ct);
			await db.CloseAsync();

			foreach (var channelRequest in channelRequests.Select((x) => x()))
			{
				Console.WriteLine($"Sending request");
				await channelRequest;
			}

			// fetch all the documents with -ing status
			// and calculate their handled time, if it's more than certain times
			// but their status still in the -ing phase
			// queue them again
			// var test = DateTimeOffset.FromUnixTimeMilliseconds(100) - DateTimeOffset.FromUnixTimeMilliseconds(100);
			// test.TotalSeconds
		}
	}
}