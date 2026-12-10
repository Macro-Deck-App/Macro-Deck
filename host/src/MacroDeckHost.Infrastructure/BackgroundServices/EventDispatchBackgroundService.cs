using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Triggers.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

public sealed class EventDispatchBackgroundService : HostReadyBackgroundService
{
	private static readonly string _variableChanged = EventIds.Qualify(EventIds.VariableChanged);

	private readonly IEventBus _bus;
	private readonly IEventSubscriptionIndex _index;
	private readonly IVariableEventAudience _variableAudience;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly StartupReadiness _readiness;
	private readonly BuiltInIntegrationRegistration _builtInRegistration;
	private readonly ILogger _logger;

	private readonly Lock _gate = new();
	private readonly Dictionary<EventTarget, Entry?> _running = [];
	private readonly Dictionary<Lane, LaneTail> _lanes = [];

	public EventDispatchBackgroundService(
		IHostApplicationLifetime lifetime,
		IEventBus bus,
		IEventSubscriptionIndex index,
		IVariableEventAudience variableAudience,
		IServiceScopeFactory scopeFactory,
		StartupReadiness readiness,
		BuiltInIntegrationRegistration builtInRegistration,
		ILogger logger)
		: base(lifetime)
	{
		_bus = bus;
		_index = index;
		_variableAudience = variableAudience;
		_scopeFactory = scopeFactory;
		_readiness = readiness;
		_builtInRegistration = builtInRegistration;
		_logger = logger.ForContext<EventDispatchBackgroundService>();
	}

	protected override async Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		await _readiness.WhenReady.WaitAsync(stoppingToken);
		_index.Rebuild();

		// Rebuilt first so events raised during this wait queue in the bus instead of being dropped.
		await _builtInRegistration.Completed.WaitAsync(stoppingToken);
		_readiness.MarkEventDispatchReady(_bus.Publish);

		var reader = _bus.Reader;
		do
		{
			while (reader.TryRead(out var occurrence))
			{
				foreach (var subscription in Resolve(occurrence))
				{
					Dispatch(subscription, occurrence, stoppingToken);
				}
			}

			// Everything held during startup was queued before the first drain, so it has been matched by now.
			_readiness.MarkStartupEventsDispatched();
		} while (await reader.WaitToReadAsync(stoppingToken));
	}

	private IReadOnlyList<EventSubscription> Resolve(EventOccurrence occurrence)
	{
		if (occurrence.Target is not { } target)
		{
			return _index.Find(occurrence.EventId);
		}

		var subscription = _index.Find(target);
		return subscription is null ? [] : [subscription];
	}

	private void Dispatch(EventSubscription subscription, EventOccurrence occurrence, CancellationToken stoppingToken)
	{
		if (EventSubscriptionMatcher.QuickReject(subscription, occurrence)
			|| occurrence.Target is null && !_variableAudience.Reaches(subscription.Owner, occurrence))
		{
			return;
		}

		var target = subscription.Target;
		Entry entry;
		lock (_gate)
		{
			entry = Enter(subscription.Owner, occurrence);
			if (_running.TryGetValue(target, out var waiting))
			{
				Hold(subscription, entry, waiting);
				return;
			}

			_running[target] = null;
		}

		_ = Task.Run(() => RunUntilNothingIsPending(subscription, entry, stoppingToken), stoppingToken);
	}

	private Entry Enter(EventTriggerOwner owner, EventOccurrence occurrence)
	{
		if (LaneOf(owner, occurrence) is not { } lane)
		{
			return new Entry(occurrence, Task.CompletedTask, null, null);
		}

		if (!_lanes.TryGetValue(lane, out var tail) || !ReferenceEquals(tail.Occurrence, occurrence))
		{
			tail = new LaneTail(occurrence, tail is null ? Task.CompletedTask : Task.WhenAll(tail.Signals));
			_lanes[lane] = tail;
		}

		var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		tail.Signals.Add(signal.Task);
		return new Entry(occurrence, tail.Predecessor, signal, lane);
	}

	private static Lane? LaneOf(EventTriggerOwner owner, EventOccurrence occurrence)
	{
		return occurrence.Target is null
			&& occurrence.Variable is { } source
			&& occurrence.EventId == _variableChanged
			&& occurrence.Parameters.TryGetValue("variable", out var value)
			&& value is string name
				? new Lane(owner, source, name)
				: null;
	}

	private void Hold(EventSubscription subscription, Entry entry, Entry? waiting)
	{
		if (waiting is not null)
		{
			_logger.Information("Replacing a waiting occurrence of {EventId} for event trigger {TriggerId} on {Owner}",
				entry.Occurrence.EventId,
				subscription.TriggerId,
				subscription.Owner);

			// The deepest depth is kept, or an unrelated occurrence would reset a chain that is running away.
			entry = entry with
			{
				Occurrence = entry.Occurrence with
				{
					CascadeDepth = Math.Max(entry.Occurrence.CascadeDepth, waiting.Occurrence.CascadeDepth)
				}
			};
			Skip(waiting);
		}

		_running[subscription.Target] = entry;
	}

	private async Task RunUntilNothingIsPending(
		EventSubscription subscription,
		Entry entry,
		CancellationToken stoppingToken)
	{
		var target = subscription.Target;
		var current = subscription;
		var next = entry;

		while (next is not null)
		{
			await RunInOrder(current, next, stoppingToken);

			lock (_gate)
			{
				next = _running[target];
				if (next is null)
				{
					_running.Remove(target);
				}
				else if (stoppingToken.IsCancellationRequested)
				{
					_running.Remove(target);
					Skip(next);
					next = null;
				}
				else
				{
					_running[target] = null;
				}
			}

			current = next is null ? null : _index.Find(target);
		}
	}

	private async Task RunInOrder(EventSubscription? subscription, Entry entry, CancellationToken stoppingToken)
	{
		if (subscription is null)
		{
			Skip(entry);
			return;
		}

		try
		{
			await entry.Predecessor.WaitAsync(stoppingToken);
			await RunOnce(subscription, entry.Occurrence, stoppingToken);
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
		}
		finally
		{
			Complete(entry);
		}
	}

	// An entry that never runs completes off the gate and only after its predecessors, or the runs
	// behind it would overtake them or continue on the dispatching thread.
	private void Skip(Entry entry)
	{
		if (entry.Signal is null)
		{
			return;
		}

		_ = entry.Predecessor.ContinueWith(_ => Complete(entry),
			CancellationToken.None,
			TaskContinuationOptions.None,
			TaskScheduler.Default);
	}

	private void Complete(Entry entry)
	{
		if (entry.Signal is null || entry.Lane is not { } lane)
		{
			return;
		}

		entry.Signal.TrySetResult();

		lock (_gate)
		{
			if (_lanes.TryGetValue(lane, out var tail) && tail.Signals.TrueForAll(signal => signal.IsCompleted))
			{
				_lanes.Remove(lane);
			}
		}
	}

	private async Task RunOnce(
		EventSubscription subscription,
		EventOccurrence occurrence,
		CancellationToken stoppingToken)
	{
		try
		{
			using var scope = _scopeFactory.CreateScope();
			var runner = scope.ServiceProvider.GetRequiredService<IEventTriggerRunner>();
			await runner.Run(subscription, occurrence, stoppingToken);
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
		}
		catch (Exception ex)
		{
			_logger.Error(ex,
				"Event trigger {TriggerId} on {Owner} failed for {EventId}",
				subscription.TriggerId,
				subscription.Owner,
				occurrence.EventId);
		}
	}

	private readonly record struct Lane(EventTriggerOwner Owner, EventVariableSource Source, string Variable);

	private sealed record Entry(EventOccurrence Occurrence, Task Predecessor, TaskCompletionSource? Signal, Lane? Lane);

	private sealed class LaneTail
	{
		public LaneTail(EventOccurrence occurrence, Task predecessor)
		{
			Occurrence = occurrence;
			Predecessor = predecessor;
		}

		public EventOccurrence Occurrence { get; }

		public Task Predecessor { get; }

		public List<Task> Signals { get; } = [];
	}
}
