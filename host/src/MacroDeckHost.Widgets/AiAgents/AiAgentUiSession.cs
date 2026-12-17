using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Ui.Sessions.InProcess;

namespace MacroDeckHost.Widgets.AiAgents;

// The client whose event is being dispatched. Only valid inside a handler, which runs under the session's lock.
internal sealed class AiAgentEventOrigin
{
	public string? ClientId { get; set; }
}

internal sealed class AiAgentUiSession<TState> : IUiSession, IOriginAwareUiSession
{
	private static readonly TimeSpan _tick = TimeSpan.FromMinutes(1);

	private readonly Func<AiAgentSnapshot, DateTimeOffset, AiAgentFormat, TState> _compute;
	private readonly IAiAgentHub _hub;
	private readonly AiAgentIcons? _icons;
	private readonly AiAgentEventOrigin _origin;
	private readonly Func<Task<AiAgentFormat?>> _resolveFormat;
	private readonly UiState<TState> _state;
	private readonly Lock _sync = new();
	private readonly TimeProvider _time;
	private readonly ITimer _timer;
	private readonly UiView _view;

	private bool _disposed;
	private AiAgentFormat _format;

	public AiAgentUiSession(
		UiSurface surface,
		IAiAgentHub hub,
		TimeProvider time,
		AiAgentFormat format,
		Func<Task<AiAgentFormat?>> resolveFormat,
		AiAgentEventOrigin origin,
		Func<AiAgentSnapshot, DateTimeOffset, AiAgentFormat, TState> compute,
		Func<UiState<TState>, Action<Action>, UiElement> build,
		AiAgentIcons? icons = null)
	{
		ArgumentNullException.ThrowIfNull(surface);
		ArgumentNullException.ThrowIfNull(hub);
		ArgumentNullException.ThrowIfNull(time);
		ArgumentNullException.ThrowIfNull(build);

		_hub = hub;
		_time = time;
		_format = format;
		_resolveFormat = resolveFormat;
		_origin = origin;
		_compute = compute;
		_state = new UiState<TState>(compute(hub.Snapshot, time.GetUtcNow(), format));
		_view = new UiView(surface, build(_state, Change));
		_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
		_view.HandlerFaulted += (_, fault)
			=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));
		_timer = time.CreateTimer(_ => _ = TickAsync(), null, _tick, _tick);
		_hub.Changed += Refresh;
		_icons = icons;
		if (_icons is not null)
		{
			_icons.Changed += Refresh;
		}

		Refresh();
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
		Dispatch(uiEvent, null);
	}

	public void Dispatch(UiEvent uiEvent, string? originClientId)
	{
		lock (_sync)
		{
			_origin.ClientId = originClientId;
			_view.Dispatch(uiEvent);
			_origin.ClientId = null;
		}
	}

	public ValueTask DisposeAsync()
	{
		_hub.Changed -= Refresh;
		if (_icons is not null)
		{
			_icons.Changed -= Refresh;
		}

		lock (_sync)
		{
			_disposed = true;
		}

		_timer.Dispose();
		_view.Dispose();

		return ValueTask.CompletedTask;
	}

	private void Change(Action change)
	{
		lock (_sync)
		{
			change();
			Refresh();
		}
	}

	private async Task TickAsync()
	{
		if (await _resolveFormat().ConfigureAwait(false) is { } format)
		{
			lock (_sync)
			{
				_format = format;
			}
		}

		Refresh();
	}

	private void Refresh()
	{
		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			using (_view.Batch())
			{
				_state.Set(_compute(_hub.Snapshot, _time.GetUtcNow(), _format));
			}
		}
	}
}
