namespace InkYard;

public static class AppConstant
{
    public static readonly string CORS_POLICY = "FrontendPolicy";
    public static readonly string DOZZLE_JSON = "dozzle-json";
    public static readonly string DOZZLE_PLAIN = "dozzle-plain";
    public static readonly string HEALTH_READY_TAG = "ready";

    // hub methods the client calls; const, because attributes need them
    public const string HUB_JOIN = "Join";
    public const string HUB_PUSH_ELEMENTS = "PushElements";
    public const string HUB_UPDATE_PRESENCE = "UpdatePresence";
    public const string HUB_FOLLOW = "Follow";
    public const string HUB_UNFOLLOW = "Unfollow";
    public const string HUB_UPDATE_VIEWPORT = "UpdateViewport";
    public const string HUB_SUMMON = "Summon";
    public const string HUB_START_PRESENTING = "StartPresenting";
    public const string HUB_STOP_PRESENTING = "StopPresenting";
    public const string HUB_SAVE_NOW = "SaveNow";

    // events the client receives
    public static readonly string EVENT_ELEMENTS = "Elements";
    public static readonly string EVENT_SAVED = "Saved";
    public static readonly string EVENT_PRESENCE = "Presence";
    public static readonly string EVENT_MEMBER_JOINED = "MemberJoined";
    public static readonly string EVENT_MEMBER_LEFT = "MemberLeft";
    public static readonly string EVENT_FOLLOWERS = "Followers";
    public static readonly string EVENT_VIEWPORT = "Viewport";
    public static readonly string EVENT_SUMMONED = "Summoned";
    public static readonly string EVENT_PRESENTING = "Presenting";
    public static readonly string EVENT_BOARD_UPDATED = "BoardUpdated";
    public static readonly string EVENT_BOARD_DELETED = "BoardDeleted";
    public static readonly string EVENT_ERROR = "Error";

    // codes of the Error event
    public static readonly string ERROR_NOT_FOUND = "NotFound";
    public static readonly string ERROR_BOARD_FULL = "BoardFull";
    public static readonly string ERROR_SERVER_BUSY = "ServerBusy";
    public static readonly string ERROR_NOT_JOINED = "NotJoined";
    public static readonly string ERROR_INVALID_NAME = "InvalidName";
    public static readonly string ERROR_ELEMENTS_REJECTED = "ElementsRejected";
    public static readonly string ERROR_PAYLOAD_TOO_LARGE = "PayloadTooLarge";
    public static readonly string ERROR_INVALID_FOLLOW = "InvalidFollow";
    public static readonly string ERROR_ALREADY_PRESENTING = "AlreadyPresenting";
}
