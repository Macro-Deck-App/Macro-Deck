using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

// Widget type ids and data keys are stored in users' decks, so their spellings are frozen.
internal static class GitHubWidgetKeys
{
	public const string OwnerId = "app.macro-deck.github";

	public const string AccountKey = "account";

	public const string TitleKey = "title";

	public const string BackgroundColorKey = "backgroundColor";

	public const string AccentColorKey = "accentColor";

	public static string Qualified(string localId)
	{
		return OwnerId + "::" + localId;
	}
}

internal interface IGitHubWidgetDefinition
{
	string LocalId { get; }

	string QualifiedId => GitHubWidgetKeys.Qualified(LocalId);

	bool UsesAccount => true;

	WidgetTypeDescriptor Descriptor();

	IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account);

	UiElement BuildView(GitHubWidgetViewContext context);

	UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts);

	GitHubWidgetState Sample(JsonElement data, string? culture);
}

internal sealed record GitHubWidgetViewContext(
	JsonElement Data,
	UiState<GitHubWidgetState> State,
	UiState<GitHubWidgetIcons> Icons,
	GitHubWidgetCommands Commands,
	int CornerRadius,
	string? Background);

internal sealed record GitHubWidgetCommands(
	Func<Uri?, UiEventOutcome> Open,
	Func<Func<IGitHubClient, CancellationToken, Task>, GitHubDemand?, UiEventOutcome> Run)
{
	public static readonly GitHubWidgetCommands None = new(_ => UiEventOutcome.Accepted,
		(_, _) => UiEventOutcome.Accepted);

	public UiEventOutcome OpenText(string? url)
	{
		return Open(url is not null && Uri.TryCreate(url, UriKind.Absolute, out var parsed) ? parsed : null);
	}
}
