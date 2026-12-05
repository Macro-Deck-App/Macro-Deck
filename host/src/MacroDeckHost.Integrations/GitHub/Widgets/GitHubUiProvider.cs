using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubUiProvider : IUiProvider
{
	private readonly GitHubHub _hub;
	private readonly Func<IUiResourceRegistry?> _resources;
	private readonly Func<string, IGitHubClient?> _clients;
	private readonly Action<string, GitHubDemand?> _refresh;
	private readonly IReadOnlyList<IGitHubWidgetDefinition> _definitions;

	public GitHubUiProvider(
		GitHubHub hub,
		Func<IUiResourceRegistry?> resources,
		Func<string, IGitHubClient?> clients,
		Action<string, GitHubDemand?> refresh,
		IReadOnlyList<IGitHubWidgetDefinition>? definitions = null)
	{
		_hub = hub;
		_resources = resources;
		_clients = clients;
		_refresh = refresh;
		_definitions = definitions ?? GitHubWidgetDefinitions.All;
	}

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new() { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive }
	];

	public async Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		var surface = request.Surface;
		foreach (var definition in _definitions)
		{
			if (UiWidgetSurface.IsConfigurationFor(surface, definition.QualifiedId))
			{
				return new UiViewSession(new UiView(surface,
					definition.BuildConfigView(UiWidgetSurface.Data(surface), _hub.Accounts)));
			}

			if (!UiWidgetSurface.IsFor(surface, definition.QualifiedId))
			{
				continue;
			}

			var registry = _resources();
			var icons = await GitHubWidgetIcons.ResolveAsync(registry, cancellationToken).ConfigureAwait(false);
			var data = UiWidgetSurface.Data(surface);

			if (UiWidgetSurface.IsSampleRequested(surface))
			{
				return new UiViewSession(new UiView(surface,
					definition.BuildView(new GitHubWidgetViewContext(data,
						new UiState<GitHubWidgetState>(definition.Sample(data, UiWidgetSurface.Culture(surface))),
						new UiState<GitHubWidgetIcons>(icons),
						GitHubWidgetCommands.None,
						UiWidgetSafeArea.RadiusOf(surface),
						GitHubWidgetData.Background(data)))));
			}

			return new GitHubWidgetSession(surface,
				definition,
				_hub,
				_clients,
				_refresh,
				icons,
				registry is null ? _resources : null);
		}

		return null;
	}
}
