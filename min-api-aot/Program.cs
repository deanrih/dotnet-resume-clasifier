using System.Text.Json;
using System.Threading.Channels;
using Dapper;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using min_api_aot;
using Qdrant.Client;
using Scalar.AspNetCore;

[module: DapperAot]

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddCors(options =>
{
	options.AddDefaultPolicy(policy =>
	{
		policy
			.AllowAnyOrigin()
			.AllowAnyMethod()
			.AllowAnyHeader();
	});
});
builder.Services.AddOpenApi();

builder.Services.AddHostedService<ContentEmbedService>();
builder.Services.AddHostedService<ContentEvaluateService>();
builder.Services.AddHostedService<ContentExtractService>();
builder.Services.AddHostedService<DocumentProcessQueueService>();
builder.Services.AddHostedService<FileUploadService>();
builder.Services.AddHostedService<QdrantCollectionCheckService>();
builder.Services.AddHostedService<SqliteCheckService>();

var defaultUnboundedChannelOption = new UnboundedChannelOptions
{
	AllowSynchronousContinuations = false,
	SingleReader = true,
	SingleWriter = false,
};

builder.Services.AddSingleton(_ => Channel.CreateUnbounded<ContentEmbed>(defaultUnboundedChannelOption));
builder.Services.AddSingleton(_ => Channel.CreateUnbounded<ContentEvaluate>(defaultUnboundedChannelOption));
builder.Services.AddSingleton(_ => Channel.CreateUnbounded<ContentExtract>(defaultUnboundedChannelOption));
builder.Services.AddSingleton(_ => Channel.CreateUnbounded<DocumentProcessQueue>(defaultUnboundedChannelOption));
builder.Services.AddSingleton(_ => Channel.CreateUnbounded<FileUpload>(defaultUnboundedChannelOption));

builder.Services.AddSingleton(_ => new QdrantClient("localhost"));
builder.Services.AddSingleton(_ => new SqliteConnection("Data Source=data.db"));

builder.Services.Configure<FormOptions>(options =>
{
	options.MultipartBodyLengthLimit = 1 * 1024 * 1024 * 1024; // 1GB
	options.MemoryBufferThreshold = 1 * 1024 * 1024; // 1MB
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
	options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
	// options.SerializerOptions.PropertyNameCaseInsensitive = true;
	options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

builder.WebHost.ConfigureKestrel(options =>
{
	options.Limits.MaxRequestBodySize = 1 * 1024 * 1024 * 1024; // 1GB
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
	app.MapScalarApiReference(options =>
	{
		options
			.WithTitle("Docs")
			.WithTheme(ScalarTheme.Laserwave)
			.WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient)
			;
	});
}

app.UseCors();

var api = app.MapGroup("/api/v1");
var docApi = api.MapGroup("/documents");

docApi.MapDocumentRoute();

app.Run();