namespace MacroDeck.Sdk.AiAgents;

/// <summary>The units the host has a name for. <see cref="AiAgentUsageLimit.Unit" /> is not limited to
/// them.</summary>
public static class AiAgentUsageUnits
{
	/// <summary>Tokens.</summary>
	public const string Tokens = "tokens";

	/// <summary>Requests.</summary>
	public const string Requests = "requests";

	/// <summary>Messages.</summary>
	public const string Messages = "messages";

	/// <summary>Credits.</summary>
	public const string Credits = "credits";

	/// <summary>Money, in <see cref="AiAgentUsageLimit.Currency" />.</summary>
	public const string Currency = "currency";
}
