using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Resources;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed record JiraIconResources(UiResource? Logo)
{
	public static readonly JiraIconResources None = new((UiResource?)null);
}

internal static class JiraWidgetIcons
{
	public const string IconFolder = "widget";

	public static async Task<JiraIconResources> ResolveAsync(
		IUiResourceRegistry? resources,
		CancellationToken cancellationToken)
	{
		if (resources is null)
		{
			return JiraIconResources.None;
		}

		try
		{
			return new JiraIconResources(await resources.GetPluginIconAsync(IconFolder, "logo", cancellationToken)
				.ConfigureAwait(false));
		}
		catch (UiResourceException)
		{
			return JiraIconResources.None;
		}
	}
}
