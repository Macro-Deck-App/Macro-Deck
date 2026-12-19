using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.GamePerformance.State;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal sealed class GamePerformanceUiProvider : IUiProvider
{
	private readonly GamePerformanceHub _hub;

	public GamePerformanceUiProvider(GamePerformanceHub hub)
	{
		_hub = hub;
	}

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new() { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
		new() { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive }
	];

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		var surface = request.Surface;
		if (UiWidgetSurface.IsConfigurationFor(surface, GamePerformanceWidgetType.QualifiedId))
		{
			return Task.FromResult<IUiSession?>(new UiViewSession(new UiView(surface,
				GamePerformanceWidgetConfigView.Build(UiWidgetSurface.Data(surface)))));
		}

		if (!UiWidgetSurface.IsFor(surface, GamePerformanceWidgetType.QualifiedId))
		{
			return Task.FromResult<IUiSession?>(null);
		}

		var data = UiWidgetSurface.Data(surface);
		var options = GamePerformanceWidgetSettings.Parse(data);
		var background = GamePerformanceWidgetSettings.BackgroundColor(data);

		if (UiWidgetSurface.IsSampleRequested(surface))
		{
			var sample = new UiState<GamePerformanceViewState>(GamePerformanceWidgetSample.Build(options));
			return Task.FromResult<IUiSession?>(new UiViewSession(new UiView(surface,
				GamePerformanceWidgetView.Build(sample, options, UiWidgetSafeArea.RadiusOf(surface), background))));
		}

		return Task.FromResult<IUiSession?>(new GamePerformanceWidgetSession(surface, options, _hub, background));
	}
}
