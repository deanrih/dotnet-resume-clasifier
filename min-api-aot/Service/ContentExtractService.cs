using System.Threading.Channels;
using Dapper;
using Microsoft.Data.Sqlite;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Util;

namespace min_api_aot;

public record ContentExtract(int DatabaseId);

public class ContentExtractService(
	Channel<ContentExtract> channel,
	SqliteConnection db
) : BackgroundService
{
	private static readonly IPageSegmenter PageSegmenter = DocstrumBoundingBoxes.Instance;
	private static readonly IWordExtractor Extractor = NearestNeighbourWordExtractor.Instance;
	private static readonly IReadingOrderDetector OrderDetector = UnsupervisedReadingOrderDetector.Instance;

	public override Task StartAsync(CancellationToken ct)
	{
		return base.StartAsync(ct);
	}

	protected override async Task ExecuteAsync(CancellationToken ct)
	{
		while (await channel.Reader.WaitToReadAsync(ct))
		{
			Console.WriteLine("Extracing!!!");
			var request = await channel.Reader.ReadAsync(ct);
			// databaseId++;

			var path = await db.QueryFirstAsync<string>(
				"""
				select path
				from "document"
				where id = @id
				""",
				new { id = request.DatabaseId }
			);

			Console.WriteLine($"Document Path: [{path}]");

			await using var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read);
			using var document = PdfDocument.Open(fileStream);

			var finalWords = new List<string>();
			foreach (var page in document.GetPages())
			{
				var words = Extractor.GetWords(page.Letters);
				// var blocks = PageSegmenter.GetBlocks(words);
				// var orderedBlocks = OrderDetector.Get(blocks);
				//
				// foreach (var block in orderedBlocks)
				// foreach (var line in block.TextLines)
				// {
				// }

				// foreach (var word in words)
				// {
				// 	if (word.ToString() is null)
				// 	{
				// 	}
				// }

				foreach (var word in words)
				{
					var wordStr = word.ToString();
					finalWords.Add(wordStr);
				}
			}

			await db.ExecuteAsync(
				"""
				update "document"
				set
					status = @status,
					handled_time = @handledTime,
					content = @content
				where id = @id
				""",
				new
				{
					status = "extracted",
					handledTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
					content = string.Join('\n', finalWords),
					id = request.DatabaseId,
				}
			);

// 		using var writer = new StreamWriter("./test-v2.md", false);
// 		writer.AutoFlush = false;
// 		await writer.FlushAsync(ct);

// 			// var builder = new PdfDocumentBuilder();
// 			// PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
//
// 			// var pageBuilder = builder.AddPage(document, 1);
// 			// pageBuilder.SetStrokeColor(0, 255, 0);
//
// 			var currentLimit = 0;
// 			// var limitMax = 32;
// 			foreach (var block in orderedBlocks)
// 			{
// 				foreach (var line in block.TextLines)
// 				{
// 					// if (currentLimit >= limitMax)
// 					// {
// 					// 	break;
// 					// }
//
// 					// var trimmed = line.Text.Trim();
//
// 					// if (string.IsNullOrWhiteSpace(trimmed))
// 					// {
// 					// 	Console.WriteLine($"[<whitespace>>]");
// 					// 	await writer.WriteLineAsync();
// 					// 	continue;
// 					// }
//
// 					// var fontSize = 0;
//
// 					// foreach (var word in line.Words)
// 					// {
// 					// 	// word.Letters[0].FontSize
// 					// }
// 					// // HashSet<string> a = new HashSet<string>();
// 					// // a.Add("asd");
// 					// Console.WriteLine($"[{trimmed}]");
//
// 					// if (Regex.IsMatch(trimmed, @"^(\*|•|\-|\d+[\.\)])\s"))
// 					// {
// 					// 	Console.WriteLine(">>> >>> >>> List/Bullet Point Detected");
// 					// 	await writer.WriteLineAsync($"- {trimmed.Substring(2).Trim()}");
// 					// 	currentLimit += 1;
// 					// 	continue;
// 					// }
//
// 					// if (trimmed == trimmed.ToUpper() && trimmed.Length <= 128)
// 					// {
// 					// 	await writer.WriteLineAsync($"## {trimmed}");
// 					// }
// 					// else
// 					// {
// 					// 	await writer.WriteLineAsync($"{trimmed}");
// 					// }
//
// 					currentLimit += 1;
// 				}
//
// 				// if (currentLimit >= limitMax)
// 				// {
// 				// 	break;
// 				// }
//
// 				// var bb = block.BoundingBox;
// 				// pageBuilder.DrawRectangle(bb.BottomLeft, bb.Width, bb.Height);
// 				// pageBuilder.AddText(block.ReadingOrder.ToString(), 10, bb.TopLeft, font);
// 			}
//
// 			// var fileBytes = builder.Build();
//
// 			// await File.WriteAllBytesAsync("./test_2.pdf", fileBytes);
		}
	}
} //