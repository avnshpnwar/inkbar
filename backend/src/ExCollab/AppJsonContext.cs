namespace ExCollab;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(Dictionary<string, List<string>>))]
[JsonSerializable(typeof(AppVersion))]
[JsonSerializable(typeof(CreateBoardRequest))]
[JsonSerializable(typeof(UpdateBoardRequest))]
[JsonSerializable(typeof(BoardResponse))]
[JsonSerializable(typeof(CreateBoardResponse))]
[JsonSerializable(typeof(SearchBoardsResponse))]
[JsonSerializable(typeof(SceneResponse))]
internal partial class AppJsonContext : JsonSerializerContext
{
}
