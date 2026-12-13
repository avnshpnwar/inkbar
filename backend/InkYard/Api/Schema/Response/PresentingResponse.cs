namespace InkYard.Api.Schema.Response;

public class PresentingResponse
{
    // null when nobody presents any more
    [JsonPropertyName("presenter")]
    public required UserPayloadResponse? Presenter { get; init; }

    internal static PresentingResponse FromPresentation(MemberPayload? presentation) => new()
    {
        Presenter = presentation == null ? null : UserPayloadResponse.FromMemberPayload(presentation)
    };
}
