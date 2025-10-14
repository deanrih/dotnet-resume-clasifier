namespace min_api_aot;

public record Document(
	int Id,
	int GroupId,
	string GroupUuid,
	string Status,
	long HandledTime,
	string Path,
	string Content);