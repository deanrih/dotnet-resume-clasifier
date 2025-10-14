using System.Threading.Channels;
using Dapper;
using Microsoft.Data.Sqlite;
using Qdrant.Client;

namespace min_api_aot;

public record FileUpload(Stream FileStream, int GroupId, string GroupUuid, string FileName);

public class FileUploadService(
	Channel<FileUpload> channel,
	QdrantClient qdrantClient,
	SqliteConnection db
) : BackgroundService
{
	private const string DirectoryName = "uploads";

	private static readonly string TargetPath = Path.Combine(Directory.GetCurrentDirectory(), DirectoryName);

	private readonly QdrantClient _qdrantClient = qdrantClient;

	public override Task StartAsync(CancellationToken ct)
	{
		if (!Directory.Exists(TargetPath))
		{
			Directory.CreateDirectory(TargetPath);
		}

		return base.StartAsync(ct);
	}

// add another background service that monitor the queue in database and send a request to file processor
	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (await channel.Reader.WaitToReadAsync(ct))
		{
			Console.WriteLine("Incoming File Upload Request");

			var (fileStream, groupId, groupUuid, fileName) = await channel.Reader.ReadAsync(ct);

			var status = "uploading";
			var handledTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			var path = Path.Combine(TargetPath, fileName);

			var id = await db.ExecuteScalarAsync<int>(
				"""
				insert into "document" (group_id, group_uuid, status, handled_time, path)
				values (@groupId, @groupUuid, @status, @handledTime, @path)
				returning id;
				""",
				new
				{
					groupId,
					groupUuid,
					status,
					handledTime,
					path
				}
			);

			await using (var targetStream = new FileStream(path, FileMode.Create, FileAccess.Write))
			{
				await fileStream.CopyToAsync(targetStream, ct);
				await fileStream.DisposeAsync();
			}

			status = "uploaded";
			handledTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

			await db.ExecuteAsync(
				"""
				update "document"
				set
				    status = @status,
				    handled_time = @handledTime
				where
				    id = @id
				    ;
				""",
				new
				{
					status,
					handledTime,
					id
				}
			);
		}
	}
}