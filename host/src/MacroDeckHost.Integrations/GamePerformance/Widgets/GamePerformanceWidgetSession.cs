using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal sealed class GamePerformanceWidgetSession : IUiSession
{
	private readonly GamePerformanceWidgetOptions _options;
	private readonly GamePerformanceHub _hub;
	private readonly UiState<GamePerformanceViewState> _state;
	private readonly UiView _view;
	private readonly Lock _sync = new();

	private bool _disposed;

	public GamePerformanceWidgetSession(
		UiSurface surface,
		GamePerformanceWidgetOptions options,
		GamePerformanceHub hub,
		string? backgroundColor)
	{
		ArgumentNullException.ThrowIfNull(surface);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(hub);

		_options = options;
		_hub = hub;
		_state = new UiState<GamePerformanceViewState>(Resolve());
		_view = new UiView(surface,
			GamePerformanceWidgetView.Build(_state, options, UiWidgetSafeArea.RadiusOf(surface), backgroundColor));
		_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
		_view.HandlerFaulted += (_, fault)
			=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));
		_hub.Changed += OnHubChanged;
	}

	public event EventHandler? Changed;

	public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

	public UiTree BuildTree()
	{
		return _view.Tree;
	}

	public IReadOnlyList<UiPatch> DrainPatches()
	{
		return _view.DrainPatches();
	}

	public void Dispatch(UiEvent uiEvent)
	{
		lock (_sync)
		{
			_view.Dispatch(uiEvent);
		}
	}

	public ValueTask DisposeAsync()
	{
		_hub.Changed -= OnHubChanged;
		lock (_sync)
		{
			_disposed = true;
		}

		_view.Dispose();
		return ValueTask.CompletedTask;
	}

	private void OnHubChanged(object? sender, EventArgs args)
	{
		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			var next = Resolve();
			if (next != _state.Value)
			{
				using (_view.Batch())
				{
					_state.Set(next);
				}
			}
		}
	}

	private GamePerformanceViewState Resolve()
	{
		return GamePerformanceViewStateResolver.Resolve(_options,
			_hub.Snapshot,
			_hub.Icon,
			_hub.FpsHistory,
			_hub.FrameTimeHistory);
	}
}
