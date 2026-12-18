namespace MacroDeckHost.Application.AiAgents;

// Every id and data key here is persisted in profiles and exports, so the spellings are frozen.
public static class AiAgentWidgetTypes
{
	public const string OwnerId = "app.macro-deck.ai-agents";

	public const string OverviewLocalId = "overview";

	public const string SessionLocalId = "session";

	public const string UsageLocalId = "usage";

	public const string UsageLimitLocalId = "usage-limit";

	public const string Overview = OwnerId + "::" + OverviewLocalId;

	public const string Session = OwnerId + "::" + SessionLocalId;

	public const string Usage = OwnerId + "::" + UsageLocalId;

	public const string UsageLimit = OwnerId + "::" + UsageLimitLocalId;

	public const string ProvidersKey = "providers";

	public const string AgentsKey = "agents";

	public const string AccentColorKey = "accentColor";

	public const string ShowFinishedKey = "showFinished";

	public const string AllowAnswersKey = "allowAnswers";

	public const string SessionModeKey = "sessionMode";

	public const string SessionModeFilter = "filter";

	public const string SessionModeChosen = "chosen";

	public const string SessionKey = "session";

	public const string KindsKey = "kinds";

	public const string StatusesKey = "statuses";

	public const string ProjectKey = "project";

	public const string OtherKind = "other";

	public const string AccountsKey = "accounts";

	public const string LimitKey = "limit";

	public const string StyleKey = "style";

	public const string StyleRing = "ring";

	public const string StyleBar = "bar";

	public const string ValueKey = "value";

	public const string ValueUsed = "used";

	public const string ValueRemaining = "remaining";

	public static bool IsAiAgentWidget(string? widgetType)
	{
		return widgetType is Overview or Session or Usage or UsageLimit;
	}

	public static bool TakesCommands(string? widgetType)
	{
		return widgetType is Overview or Session;
	}
}
