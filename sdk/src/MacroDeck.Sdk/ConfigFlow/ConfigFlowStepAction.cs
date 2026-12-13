using MacroDeck.Localization;

namespace MacroDeck.Sdk.ConfigFlow;

/// <summary>
/// A command a config flow step offers next to Back and Continue, for example "Search again" or "Test
/// connection". Clicking it calls <see cref="IConfigFlow.RunActionAsync" /> with this <see cref="Id" />.
/// </summary>
public sealed class ConfigFlowStepAction
{
	/// <summary>Identifies the action within its step; passed back as the action id.</summary>
	public required string Id { get; init; }

	public required LocalizedText Label { get; init; }
}
