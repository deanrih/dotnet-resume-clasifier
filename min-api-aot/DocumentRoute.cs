using System.IO.Compression;
using System.Threading.Channels;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

namespace min_api_aot;

public static class DocumentRoute
{
	private static readonly string[] AllowedFileExtensions =
	[
		".docx",
		".pdf",
		".txt",
		".md"
	];

	/* https://developer.mozilla.org/en-US/docs/Web/HTTP/Guides/MIME_types/Common_types */
	private static readonly string[] AllowedContentTypes =
	[
		"application/vnd.openxmlformats-officedocument.wordprocessingml.document",
		"application/pdf",
		"text/plain",
		"text/markdown"
	];

	private static readonly byte[][] AllowedMagicNumbers =
	[
		/* zip header for docx */
		[0x50, 0x4B, 0x03, 0x04],
		/* pdf header*/
		"%PDF-"u8.ToArray()
	];

	public static IEndpointRouteBuilder MapDocumentRoute(this IEndpointRouteBuilder endPoint)
	{
		endPoint.MapPost("/upload", HandleUpload).DisableAntiforgery();
		endPoint.MapPost("/evaluate", HandleEvaluate);

		return endPoint;
	}

	private static async Task<IResult> HandleEvaluate(Channel<DocumentProcessQueue> channel)
	{
		await channel.Writer.WriteAsync(new DocumentProcessQueue());

		return Results.Ok();
	}

	private static async Task<IResult> HandleUpload(
		[FromForm(Name = "file_cv")] IFormFile filecv,
		[FromForm(Name = "file_report")] IFormFile filerp,
		Channel<FileUpload> channel,
		SqliteConnection db,
		CancellationToken ct
	)
	{
		if (
			filecv.Length >= (8 * 10 * 1024) ||
			filerp.Length >= (8 * 10 * 1024)
		)
		{
			Console.WriteLine("File size too big");
			return Results.BadRequest();
		}

		Console.WriteLine($"FileCV: [{filecv.ContentType}]");
		Console.WriteLine($"FileReport: [{filerp.ContentType}]");

		if (await VerifyFile(filecv, ct) != Results.Ok())
		{
			Console.WriteLine($"FileCV is not a valid file");
			return Results.BadRequest();
		}

		if (await VerifyFile(filerp, ct) != Results.Ok())
		{
			Console.WriteLine($"FileReport is not a valid file");
			return Results.BadRequest();
		}

		var groupUuid = Guid.CreateVersion7().ToString();

		var filecvFileName = Path.GetFileNameWithoutExtension(filecv.FileName);
		var filerpFileName = Path.GetFileNameWithoutExtension(filerp.FileName);

		var filecvFileExtension = Path.GetExtension(filecv.FileName);
		var filerpFileExtension = Path.GetExtension(filerp.FileName);

		var filecvNewNameParts = new[] { "filecv", groupUuid, filecvFileName };
		var filerpNewNameParts = new[] { "filerp", groupUuid, filerpFileName };

		var filecvNewName = string.Join('_', filecvNewNameParts);
		var filerpNewName = string.Join('_', filerpNewNameParts);

		var finalFilecvNewName = $"{filecvNewName}{filecvFileExtension}";
		var finalFilerpNewName = $"{filerpNewName}{filerpFileExtension}";

		Console.WriteLine($"Filecv: [{finalFilecvNewName}]");
		Console.WriteLine($"Filerp: [{finalFilerpNewName}]");

		var groupId = await db.ExecuteScalarAsync<int>(
			"""
			select coalesce(
				(
					select "group_id"
					from "document"
					group by "id", "group_id"
					order by "id" desc
					limit 1
				),
				0
			) + 1 as "group_id";
			"""
		);

		var filecvMemStream = await CopyToMemoryStreamAsync(filecv);
		var filerpMemStream = await CopyToMemoryStreamAsync(filerp);

		await channel.Writer.WriteAsync(new FileUpload(filecvMemStream, groupId, groupUuid, finalFilecvNewName), ct);
		await channel.Writer.WriteAsync(new FileUpload(filerpMemStream, groupId, groupUuid, finalFilerpNewName), ct);

		return Results.Ok();
	}

	private static async Task<Stream> CopyToMemoryStreamAsync(IFormFile file)
	{
		var targetStream = new MemoryStream();
		await file.CopyToAsync(targetStream);
		targetStream.Position = 0;
		return targetStream;
	}

	private static async Task<IResult> VerifyFile(
		IFormFile file,
		CancellationToken ct = default
	)
	{
		var fileExtension = Path.GetExtension(file.FileName);

		// reject invalid content type
		if (!AllowedContentTypes.Contains(file.ContentType))
		{
			Console.WriteLine($"Invalid Content Type: [{file.ContentType}]");
			return Results.BadRequest();
		}

		// reject invalid file extensions if it has an extension and if it's not a plain text
		ReadOnlySpan<string> plainText = AllowedContentTypes.AsSpan(2, 2);
		var isBasicallyPlainText = plainText.Contains(file.ContentType);

		if (isBasicallyPlainText)
		{
			return Results.Ok();
		}

		if (
			!string.IsNullOrWhiteSpace(fileExtension) &&
			!AllowedFileExtensions.Contains(fileExtension)
		)
		{
			Console.WriteLine($"Invalid File Extension: [{fileExtension}]");
			return Results.BadRequest();
		}

		await using var fileStream = file.OpenReadStream();
		if (fileStream.CanSeek)
		{
			return await VerifyMagicNumber(fileStream, file.ContentType, ct);
		}

		await using var memoryStream = new MemoryStream();
		await file.CopyToAsync(memoryStream, ct);
		memoryStream.Position = 0;

		return await VerifyMagicNumber(memoryStream, file.ContentType, ct);
	}

	private static async Task<IResult> VerifyMagicNumber(
		Stream stream,
		string contentType,
		CancellationToken ct = default)
	{
		var magicNumber = contentType switch
		{
			"application/vnd.openxmlformats-officedocument.wordprocessingml.document" => AllowedMagicNumbers[0],
			"application/pdf" => AllowedMagicNumbers[1],
			_ => []
		};

		Console.WriteLine($"Checking Magic Number For Content Type: [{contentType}]");
		if (magicNumber.Length == 0)
		{
			Console.WriteLine(
				$"Invalid Magic Number For Content Type: [{contentType}] as it is unsupported/unrecognized Content Type");
			return Results.BadRequest();
		}

		if (stream.Length <= magicNumber.Length)
		{
			Console.WriteLine(
				$"Invalid Magic Number: [{stream.Length}] bytes long, expected [{magicNumber.Length}] bytes long");
			return Results.BadRequest();
		}

		var buffer = new byte[magicNumber.Length];
		long bytesRead = await stream.ReadAsync(buffer, 0, magicNumber.Length, ct);

		if (bytesRead < magicNumber.Length || !buffer.SequenceEqual(magicNumber))
		{
			Console.WriteLine($"Invalid Magic Number: [{bytesRead}] bytes read");
			return Results.BadRequest();
		}

		if (contentType != AllowedContentTypes[0])
		{
			return Results.Ok();
		}

		await using var zipArchive = new ZipArchive(stream, ZipArchiveMode.Read);
		var isDocx = zipArchive.Entries.Any((x) => x.FullName == "word/document.xml");

		if (isDocx)
		{
			return Results.Ok();
		}

		Console.WriteLine($"Invalid Docx File");
		return Results.BadRequest();
	}
}