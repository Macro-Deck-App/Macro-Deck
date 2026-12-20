namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// The capabilities a <see cref="WidgetTypeRequirement" /> can name. Each value is the capability kind an
/// integration declares for it, so a plugin that provides one meets every requirement on it.
/// </summary>
public static class WidgetTypeCapabilities
{
	/// <summary>A source of AI agent sessions, requests or usage limits.</summary>
	public const string AiAgentProvider = "ai-agent-provider";

	/// <summary>A music player.</summary>
	public const string MusicPlayer = "music-player";

	/// <summary>A weather source.</summary>
	public const string Weather = "weather";

	/// <summary>A calendar source.</summary>
	public const string Calendar = "calendar";

	/// <summary>An email inbox source.</summary>
	public const string EmailInbox = "email-inbox";

	/// <summary>A source of device battery levels.</summary>
	public const string BatteryProvider = "battery-provider";

	/// <summary>
	/// The features a requirement on <see cref="AiAgentProvider" /> can name. A provider includes a feature
	/// when it reports that kind of data.
	/// </summary>
	public static class AiAgentFeatures
	{
		/// <summary>Agent sessions and what they are doing.</summary>
		public const string Sessions = "sessions";

		/// <summary>Requests an agent waits on, such as a permission prompt or a question.</summary>
		public const string Interactions = "interactions";

		/// <summary>Usage limits of agent accounts.</summary>
		public const string Usage = "usage";
	}
}
