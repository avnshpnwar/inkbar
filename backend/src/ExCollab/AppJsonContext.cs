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
[JsonSerializable(typeof(List<SnapshotResponse>))]
[JsonSerializable(typeof(RawJson))]
[JsonSerializable(typeof(List<RawJson>))]
[JsonSerializable(typeof(JoinRequest))]
[JsonSerializable(typeof(FollowRequest))]
[JsonSerializable(typeof(JoinResponse))]
[JsonSerializable(typeof(ElementsResponse))]
[JsonSerializable(typeof(PresenceResponse))]
[JsonSerializable(typeof(UserPayloadResponse))]
[JsonSerializable(typeof(MemberResponse))]
[JsonSerializable(typeof(MemberLeftResponse))]
[JsonSerializable(typeof(FollowersResponse))]
[JsonSerializable(typeof(BoardUpdatedResponse))]
[JsonSerializable(typeof(ErrorResponse))]
internal partial class AppJsonContext : JsonSerializerContext
{
}
