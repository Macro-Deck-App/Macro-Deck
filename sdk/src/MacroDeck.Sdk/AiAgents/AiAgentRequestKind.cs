namespace MacroDeck.Sdk.AiAgents;

/// <summary>What kind of answer an <see cref="AiAgentRequest" /> expects.</summary>
public enum AiAgentRequestKind
{
	/// <summary>Shown, but not answerable from Macro Deck.</summary>
	Unknown = 0,

	/// <summary>The agent needs permission, e.g. to run a command. Answered with
	/// <see cref="AiAgentResponseKind.Approve" /> or <see cref="AiAgentResponseKind.Deny" />, or with one of
	/// the options when there are any.</summary>
	Approval = 1,

	/// <summary>A yes or no question. Answered like <see cref="Approval" />.</summary>
	Confirmation = 2,

	/// <summary>Exactly one of the options.</summary>
	SingleChoice = 3,

	/// <summary>Several of the options.</summary>
	MultipleChoice = 4,

	/// <summary>Free text.</summary>
	Text = 5
}
