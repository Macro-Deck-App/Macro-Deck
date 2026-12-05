using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Resources;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubWidgetIcons(UiResource? Logo)
{
	public static readonly GitHubWidgetIcons None = new((UiResource?)null);

	public const string IconFolder = "widget";

	public static async Task<GitHubWidgetIcons> ResolveAsync(
		IUiResourceRegistry? resources,
		CancellationToken cancellationToken)
	{
		if (resources is null)
		{
			return None;
		}

		try
		{
			return new GitHubWidgetIcons(await resources.GetPluginIconAsync(IconFolder, "logo", cancellationToken)
				.ConfigureAwait(false));
		}
		catch (UiResourceException)
		{
			return None;
		}
	}
}
