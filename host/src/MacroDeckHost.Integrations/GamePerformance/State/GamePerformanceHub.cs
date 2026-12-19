using MacroDeck.Ui.Model.Resources;

namespace MacroDeckHost.Integrations.GamePerformance.State;

internal sealed class GamePerformanceHub
{
	public const int HistoryCapacity = 300;

	private readonly Lock _sync = new();

	private GamePerformanceSnapshot _snapshot = GamePerformanceSnapshot.NoGame;
	private UiResource? _icon;
	private IReadOnlyList<double?> _fpsHistory = [];
	private IReadOnlyList<double?> _frameTimeHistory = [];

	public event EventHandler? Changed;

	public GamePerformanceSnapshot Snapshot
	{
		get
		{
			lock (_sync)
			{
				return _snapshot;
			}
		}
	}

	public UiResource? Icon
	{
		get
		{
			lock (_sync)
			{
				return _icon;
			}
		}
	}

	public IReadOnlyList<double?> FpsHistory
	{
		get
		{
			lock (_sync)
			{
				return _fpsHistory;
			}
		}
	}

	public IReadOnlyList<double?> FrameTimeHistory
	{
		get
		{
			lock (_sync)
			{
				return _frameTimeHistory;
			}
		}
	}

	public void Update(GamePerformanceSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		lock (_sync)
		{
			if (snapshot == _snapshot)
			{
				return;
			}

			_snapshot = snapshot;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void SetIcon(UiResource? icon)
	{
		lock (_sync)
		{
			if (icon == _icon)
			{
				return;
			}

			_icon = icon;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void SetHistory(IReadOnlyList<double?>? fps, IReadOnlyList<double?>? frameTime)
	{
		lock (_sync)
		{
			_fpsHistory = fps ?? _fpsHistory;
			_frameTimeHistory = frameTime ?? _frameTimeHistory;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void Reset()
	{
		lock (_sync)
		{
			_snapshot = GamePerformanceSnapshot.NoGame;
			_icon = null;
			_fpsHistory = [];
			_frameTimeHistory = [];
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}
}
