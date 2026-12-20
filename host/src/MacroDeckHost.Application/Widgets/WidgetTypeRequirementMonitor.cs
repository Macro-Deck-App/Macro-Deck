using System.Text.Json;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Ui.Sessions;
using Mediator;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Widgets;

public sealed class WidgetTypeRequirementMonitor : IDisposable
{
	public static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(500);

	private const string UnavailableMessage = "The provider of this widget is no longer available.";

	private readonly IWidgetTypeRegistry _widgetTypes;
	private readonly IWidgetTypeRequirements _requirements;
	private readonly IIntegrationRegistry _integrations;
	private readonly UiSessionRegistry _sessions;
	private readonly UnavailableWidgetSessionRecovery _recovery;
	private readonly IPublisher _publisher;
	private readonly ILogger _logger;
	private readonly SemaphoreSlim _recompute = new(1, 1);
	private readonly ITimer _timer;
	private HashSet<string> _listed;

	public WidgetTypeRequirementMonitor(
		IWidgetTypeRegistry widgetTypes,
		IWidgetTypeRequirements requirements,
		IIntegrationRegistry integrations,
		UiSessionRegistry sessions,
		UnavailableWidgetSessionRecovery recovery,
		IPublisher publisher,
		TimeProvider time,
		ILogger logger)
	{
		_widgetTypes = widgetTypes;
		_requirements = requirements;
		_integrations = integrations;
		_sessions = sessions;
		_recovery = recovery;
		_publisher = publisher;
		_logger = logger.ForContext<WidgetTypeRequirementMonitor>();
		_listed = Listed();
		_timer = time.CreateTimer(_ => _ = RecomputeAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

		_integrations.AvailabilityChanged += OnAvailabilityChanged;
	}

	// A plugin restart unregisters and registers it again: acting only once the changes settle keeps
	// its widgets and the picker from dropping and reappearing in between.
	public void Schedule()
	{
		_timer.Change(SettleDelay, Timeout.InfiniteTimeSpan);
	}

	public void Dispose()
	{
		_integrations.AvailabilityChanged -= OnAvailabilityChanged;
		_timer.Dispose();
	}

	private void OnAvailabilityChanged(object? sender, IntegrationAvailabilityChangedEventArgs e)
	{
		Schedule();
	}

	private async Task RecomputeAsync()
	{
		await _recompute.WaitAsync().ConfigureAwait(false);
		try
		{
			var listed = Listed();
			var withdrawn = _listed.Except(listed).ToList();
			var changed = !listed.SetEquals(_listed);
			_listed = listed;

			if (changed)
			{
				foreach (var widgetType in withdrawn)
				{
					InvalidateSessionsOf(widgetType);
				}

				await _publisher.Publish(new WidgetTypeCatalogChangedNotification()).ConfigureAwait(false);
			}

			_recovery.Reevaluate();
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception, "Re-evaluating the widget type requirements failed");
		}
		finally
		{
			_recompute.Release();
		}
	}

	private HashSet<string> Listed()
	{
		return
		[
			.. _widgetTypes.All
				.Where(_requirements.IsMet)
				.Select(entry => entry.WidgetTypeId)
		];
	}

	private void InvalidateSessionsOf(string widgetTypeId)
	{
		if (!_widgetTypes.TryResolve(widgetTypeId, out var entry))
		{
			return;
		}

		foreach (var session in _sessions.SessionsForProvider(entry.ProviderId))
		{
			if (WidgetTypeOf(session.Surface) is { } spelling
				&& string.Equals(_widgetTypes.Resolve(spelling), widgetTypeId, StringComparison.Ordinal))
			{
				_sessions.TryInvalidate(session.SessionId,
					UiSessionErrorCodes.ProviderUnavailable,
					UnavailableMessage,
					true);
			}
		}
	}

	private static string? WidgetTypeOf(UiSurface surface)
	{
		foreach (var key in (string[])[UiWidgetSurfaceAttributes.WidgetType, UiConfigSurfaceAttributes.WidgetType])
		{
			if (surface.Attributes.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String)
			{
				return value.GetString();
			}
		}

		return null;
	}
}

public sealed class WidgetTypeRequirementMonitorHandler
	: INotificationHandler<IntegrationStateChangedNotification>,
		INotificationHandler<IntegrationCatalogChangedNotification>
{
	private readonly WidgetTypeRequirementMonitor _monitor;

	public WidgetTypeRequirementMonitorHandler(WidgetTypeRequirementMonitor monitor)
	{
		_monitor = monitor;
	}

	public ValueTask Handle(IntegrationStateChangedNotification notification, CancellationToken cancellationToken)
	{
		_monitor.Schedule();
		return ValueTask.CompletedTask;
	}

	public ValueTask Handle(IntegrationCatalogChangedNotification notification, CancellationToken cancellationToken)
	{
		_monitor.Schedule();
		return ValueTask.CompletedTask;
	}
}
