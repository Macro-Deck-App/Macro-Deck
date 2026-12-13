using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Platform.Applications;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.System.WindowStates;

namespace MacroDeckHost.Integrations.System.Variables;

internal static class WindowStateOptions
{
	public static readonly IReadOnlyList<ActionParameterOption> All =
	[
		Option(ApplicationWindowState.NotRunning, Strings.NotRunning()),
		Option(ApplicationWindowState.NoWindow, Strings.NoWindow()),
		Option(ApplicationWindowState.Minimized, Strings.Minimized()),
		Option(ApplicationWindowState.Normal, Strings.Normal()),
		Option(ApplicationWindowState.Maximized, Strings.Maximized()),
		Option(ApplicationWindowState.Fullscreen, Strings.Fullscreen())
	];

	private static ActionParameterOption Option(ApplicationWindowState state, LocalizedText label)
	{
		return new ActionParameterOption { Value = ApplicationWindowStates.ToWireValue(state), Label = label };
	}
}
