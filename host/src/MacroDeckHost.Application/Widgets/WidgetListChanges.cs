using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Widgets;

public sealed class WidgetListChanges
{
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private Task _raising = Task.CompletedTask;

	public WidgetListChanges(ILogger logger)
	{
		_logger = logger.ForContext<WidgetListChanges>();
	}

	public event EventHandler? Changed;

	// Off the publishing thread and in order, so an integration's handler never holds up the change itself.
	public void Raise()
	{
		lock (_gate)
		{
			_raising = _raising.ContinueWith(_ => Invoke(),
				CancellationToken.None,
				TaskContinuationOptions.None,
				TaskScheduler.Default);
		}
	}

	private void Invoke()
	{
		if (Changed is not { } changed)
		{
			return;
		}

		foreach (var handler in changed.GetInvocationList().Cast<EventHandler>())
		{
			try
			{
				handler(this, EventArgs.Empty);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Error(exception, "A widget list change handler failed");
			}
		}
	}
}
