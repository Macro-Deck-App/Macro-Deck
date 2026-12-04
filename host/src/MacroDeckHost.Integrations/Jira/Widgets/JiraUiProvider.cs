using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed class JiraUiProvider : IUiProvider
{
	private readonly IJiraInstances _instances;
	private readonly Func<IUiResourceRegistry?> _resources;
	private readonly TimeProvider _time;

	public JiraUiProvider(IJiraInstances instances, Func<IUiResourceRegistry?> resources, TimeProvider time)
	{
		_instances = instances;
		_resources = resources;
		_time = time;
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

		if (UiWidgetSurface.IsConfigurationFor(surface, JiraWidgetType.QualifiedId))
		{
			return new UiViewSession(new UiView(surface,
				JiraWidgetConfigView.Build(UiWidgetSurface.Data(surface), _instances.Instances)));
		}

		if (!UiWidgetSurface.IsFor(surface, JiraWidgetType.QualifiedId))
		{
			return null;
		}

		var data = UiWidgetSurface.Data(surface);
		var options = JiraWidgetSettings.Parse(data);
		var background = JiraWidgetSettings.BackgroundColor(data);
		var registry = _resources();
		var icons = await JiraWidgetIcons.ResolveAsync(registry, cancellationToken).ConfigureAwait(false);

		if (UiWidgetSurface.IsSampleRequested(surface))
		{
			return new UiViewSession(new UiView(surface,
				JiraWidgetView.Build(new UiState<JiraViewState>(JiraWidgetSample.Build(options)),
					options,
					new UiState<JiraIconResources>(icons),
					JiraWidgetCommands.None,
					UiWidgetSafeArea.RadiusOf(surface),
					background)));
		}

		return new JiraWidgetSession(surface,
			options,
			_instances,
			_time,
			icons,
			registry is null ? _resources : null,
			background);
	}
}
