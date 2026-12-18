namespace MacroDeck.Sdk.AiAgents;

/// <summary>Common values for <see cref="AiAgentUsageLimit.Kind" />, which is not limited to them.</summary>
public static class AiAgentLimitKinds
{
	/// <summary>A limit that resets after a period.</summary>
	public const string RateLimit = "rate-limit";

	/// <summary>An amount included in a plan.</summary>
	public const string Quota = "quota";

	/// <summary>A spending limit.</summary>
	public const string Budget = "budget";

	/// <summary>The context window of a session.</summary>
	public const string Context = "context";
}
