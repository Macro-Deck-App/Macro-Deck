namespace MacroDeck.Sdk.AiAgents;

/// <summary>Whether an account's usage is current.</summary>
public enum AiAgentUsageAvailability
{
	/// <summary>The provider cannot tell.</summary>
	Unknown = 0,

	/// <summary>Current.</summary>
	Available = 1,

	/// <summary>Cannot be read right now; the limits are the last known ones.</summary>
	Unavailable = 2,

	/// <summary>Cannot be read until the user does something, e.g. signs in again.</summary>
	AttentionRequired = 3
}
