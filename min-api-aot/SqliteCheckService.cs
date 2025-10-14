using System.Threading.Channels;
using Dapper;
using Microsoft.Data.Sqlite;

// using SQLitePCL;

namespace min_api_aot;

public class SqliteCheckService(
	SqliteConnection db,
	Channel<DocumentProcessQueue> channel
) : BackgroundService
{
	private const string CollectionName = "embedding";

	public override async Task StartAsync(CancellationToken ct)
	{
		await db.ExecuteAsync(
			"""
			create table if not exists document (
				id integer primary key autoincrement,
				group_id integer not null,
				group_uuid text not null,
				status text,
				handled_time integer,
				path text,
				content text
			)
			"""
		);
		
		await base.StartAsync(ct);
		// raw.sqlite3_update_hook(db.Handle, OnUpdate, new object());
	}

	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (!ct.IsCancellationRequested)
		{
			await channel.Writer.WriteAsync(new DocumentProcessQueue(), ct);

			await Task.Delay(10_000, ct);
		}
	}
}