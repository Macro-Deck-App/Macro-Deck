using System.Text.Json;
using MacroDeck.Sdk.Devices;
using MacroDeck.Ui.Components;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Application.Profiles;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Actions;
using MacroDeckHost.Application.Ui.Transport.Messages.UiSessions;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Widgets;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Devices.Surfaces;

/// <summary>
/// Resolves a reported interaction against the session's current surface and runs it through the
/// host's own trigger pipeline. Flow execution is never reimplemented here and never handed to the
/// provider: the same handler a client press goes through runs it, under the device's origin id.
/// </summary>
public sealed class DeviceInteractionRouter
{
	// A hardware press waits this long for a plugin tile's tree. Past it the press is absorbed rather than
	// running flows under a control that may be shown as disabled.
	private static readonly TimeSpan _treeDeadline = TimeSpan.FromSeconds(1);

	// Matches the on-screen slider, which sends at most one adjust per 100 ms.
	private static readonly TimeSpan _dragAdjustInterval = TimeSpan.FromMilliseconds(100);
	private static readonly TimeSpan _dragIdleCommit = TimeSpan.FromMilliseconds(300);

	private static readonly string[] _shortPressPhases =
		[WidgetTriggerTypes.TouchStart, WidgetTriggerTypes.TouchEnd, WidgetTriggerTypes.ShortPress];

	private static readonly string[] _longPressPhases =
		[WidgetTriggerTypes.TouchStart, WidgetTriggerTypes.LongPress, WidgetTriggerTypes.TouchEnd];

	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IHostLockState _lockState;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;
	private readonly IProfileRegistry _profiles;
	private readonly Lock _dragGate = new();
	private readonly Dictionary<(DeviceSurfaceSession Session, string WidgetId), AnalogDrag> _drags = [];

	public DeviceInteractionRouter(
		IServiceScopeFactory scopeFactory,
		IHostLockState lockState,
		TimeProvider timeProvider,
		ILogger logger,
		IProfileRegistry profiles)
	{
		_profiles = profiles;
		_scopeFactory = scopeFactory;
		_lockState = lockState;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<DeviceInteractionRouter>();
	}

	public async Task<DeviceInteractionOutcome> SubmitAsync(
		DeviceSurfaceSession session,
		DeviceInteraction interaction,
		CancellationToken cancellationToken)
	{
		if (interaction is { Kind: DeviceInteractionKind.Release, Target.WidgetId: { Length: > 0 } released })
		{
			session.KeyImages?.Release(released);
		}

		if (_lockState.IsLocked)
		{
			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.HostLocked);
		}

		// A widget id the device is no longer rendering executes nothing, but never ends the session:
		// the device is expected to catch up on the next surface and press again.
		if (interaction.Target.WidgetId is not { Length: > 0 } widgetId
			|| session.LastPushed is not { } surface
			|| surface.Widgets.All(widget => !string.Equals(widget.Id, widgetId, StringComparison.Ordinal)))
		{
			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.WidgetNotOnSurface);
		}

		switch (interaction.Kind)
		{
			case DeviceInteractionKind.Press:
				session.KeyImages?.Press(widgetId);
				await Presses(session).PressAsync(widgetId);
				return DeviceInteractionOutcome.Accepted;
			case DeviceInteractionKind.Release:
				await Presses(session).ReleaseAsync(widgetId);
				return DeviceInteractionOutcome.Accepted;
			case DeviceInteractionKind.ShortPress:
				session.KeyImages?.Flash(widgetId);
				return await ExecuteWholePressAsync(session,
					widgetId,
					WidgetTriggerTypes.ShortPress,
					_shortPressPhases);
			case DeviceInteractionKind.LongPress:
				session.KeyImages?.Flash(widgetId);
				return await ExecuteWholePressAsync(session, widgetId, WidgetTriggerTypes.LongPress, _longPressPhases);
			case DeviceInteractionKind.Analog when interaction.Value is { } position
				&& double.IsFinite(position)
				&& DeviceAnalog.TakesAnalog(surface.Widgets
					.First(widget => string.Equals(widget.Id, widgetId, StringComparison.Ordinal))
					.Type):
				SubmitAnalog(session, widgetId, position);
				return DeviceInteractionOutcome.Accepted;
			default:
				return DeviceInteractionOutcome.NotSupported;
		}
	}

	private void SubmitAnalog(DeviceSurfaceSession session, string widgetId, double position)
	{
		var key = (session, widgetId);
		AnalogDrag drag;
		lock (_dragGate)
		{
			if (_drags.TryGetValue(key, out var running))
			{
				running.Report(position, _timeProvider.GetUtcNow());
				return;
			}

			drag = new AnalogDrag();
			drag.Report(position, _timeProvider.GetUtcNow());
			_drags[key] = drag;
		}

		_ = DragAsync(session, widgetId, key, drag);
	}

	private async Task DragAsync(
		DeviceSurfaceSession session,
		string widgetId,
		(DeviceSurfaceSession Session, string WidgetId) key,
		AnalogDrag drag)
	{
		DevicePressClaim? claim = null;
		try
		{
			claim = await ClaimAsync(session, widgetId);
			double? last = null;
			while (CanMove(session, widgetId))
			{
				double? position;
				DateTimeOffset lastReportAt;
				Task woken;
				lock (_dragGate)
				{
					(position, lastReportAt, woken) = drag.Take();
				}

				if (position is { } next)
				{
					last = next;
					claim.DispatchAnalog(next, false);
					await Task.Delay(_dragAdjustInterval, _timeProvider);
					continue;
				}

				var idle = _dragIdleCommit - (_timeProvider.GetUtcNow() - lastReportAt);
				if (idle > TimeSpan.Zero)
				{
					await woken.WaitAsync(idle, _timeProvider).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
					continue;
				}

				lock (_dragGate)
				{
					if (drag.HasPending)
					{
						continue;
					}

					_drags.Remove(key);
				}

				if (last is { } level)
				{
					claim.DispatchAnalog(level, true);
				}

				return;
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Warning(exception,
				"Failed to move widget {WidgetId} to the position device {DeviceId} reported",
				widgetId,
				session.DeviceId);
		}
		finally
		{
			lock (_dragGate)
			{
				if (_drags.TryGetValue(key, out var current) && current == drag)
				{
					_drags.Remove(key);
				}
			}

			if (claim is not null)
			{
				await claim.DisposeAsync();
			}
		}
	}

	private bool CanMove(DeviceSurfaceSession session, string widgetId)
	{
		return !_lockState.IsLocked && !session.Closed && session.OwningFolderIdOf(widgetId) is not null;
	}

	public async Task<DevicePressClaim> ClaimAsync(DeviceSurfaceSession session, string widgetId)
	{
		var widget = session.LastPushed?.Widgets
			.FirstOrDefault(candidate => string.Equals(candidate.Id, widgetId, StringComparison.Ordinal));
		var type = widget?.Type;
		if (type is null
			|| !string.Equals(type, WidgetTypeIds.Slider, StringComparison.Ordinal)
			&& WidgetTypeIds.BuiltIn.Contains(type, StringComparer.Ordinal))
		{
			return DevicePressClaim.None;
		}

		var spacing = session.LastPushed!.Layout.WidgetSpacing;

		IUiSessionBroker? broker = null;
		string? sessionId = null;
		try
		{
			await using var scope = _scopeFactory.CreateAsyncScope();
			broker = scope.ServiceProvider.GetRequiredService<IUiSessionBroker>();

			// A principal of its own, so the opener never hands back a session a client or another press holds.
			var ticket = scope.ServiceProvider.GetRequiredService<IWidgetUiSessionOpener>()
				.Open(new OpenWidgetUiSessionRequest { WidgetId = widgetId },
					$"device:{session.DeviceId:N}:{Guid.NewGuid():N}",
					false);

			if (!ticket.Accepted)
			{
				// No provider at all means no tree to answer with, which is what a client falls back from too.
				return ticket.Code == UiSessionErrorCodes.ProviderUnavailable
					? DevicePressClaim.None
					: DevicePressClaim.Absorbing(null, null);
			}

			sessionId = ticket.SessionId;
			using var deadline = new CancellationTokenSource(_treeDeadline, _timeProvider);
			if (await broker.FirstTreeAsync(sessionId, deadline.Token) is { } tree)
			{
				return DevicePressClaim.From(broker,
					sessionId,
					JsonDocument.Parse(tree.Utf8),
					SpanInCells(widget!.Width, spacing),
					SpanInCells(widget.Height, spacing));
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Warning(exception,
				"The tree of widget {WidgetId} did not answer device {DeviceId}'s press; it is absorbed",
				widgetId,
				session.DeviceId);
		}

		return DevicePressClaim.Absorbing(broker, sessionId);
	}

	/// <summary>
	/// Runs one widget trigger under the device's origin and reports what the host's pipeline made of it.
	/// A trigger that did not run comes back as a rejection rather than as an acceptance: a provider that
	/// is told "accepted" for a press that executed nothing has no way to learn otherwise.
	/// </summary>
	public async Task<DeviceInteractionOutcome> ExecuteTriggerAsync(
		DeviceSurfaceSession session,
		string widgetId,
		string triggerType,
		DevicePressClaim claim)
	{
		// The folder the widget lives in, not the one on screen: a widget pinned into the current folder
		// is rendered here but is only addressable under its own folder.
		if (session.OwningFolderIdOf(widgetId) is not { } folderId)
		{
			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.WidgetNotOnSurface);
		}

		if (claim.TakesPress)
		{
			if (_lockState.IsLocked)
			{
				return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.HostLocked);
			}

			claim.Dispatch(triggerType);
			return DeviceInteractionOutcome.Accepted;
		}

		try
		{
			await using var scope = _scopeFactory.CreateAsyncScope();
			var handler = scope.ServiceProvider
				.GetRequiredService<IUiTransportMessageHandler<ExecuteActionButtonTriggerRequest,
					ExecuteActionButtonTriggerResponse>>();

			var response = await handler.Handle(new ExecuteActionButtonTriggerRequest
				{
					WidgetId = widgetId,
					FolderId = folderId,
					TriggerType = triggerType,
					OriginDeviceId = session.DeviceId
				},
				CancellationToken.None);

			if (response.Success)
			{
				return DeviceInteractionOutcome.Accepted;
			}

			_logger.Debug("Trigger {TriggerType} on widget {WidgetId} for device {DeviceId} did not succeed: {Code}",
				triggerType,
				widgetId,
				session.DeviceId,
				response.Error?.Code);

			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.TriggerFailed);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception,
				"Failed to run trigger {TriggerType} on widget {WidgetId} for device {DeviceId}",
				triggerType,
				widgetId,
				session.DeviceId);

			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.TriggerFailed);
		}
	}

	private async Task<DeviceInteractionOutcome> ExecuteWholePressAsync(
		DeviceSurfaceSession session,
		string widgetId,
		string triggerType,
		string[] phases)
	{
		var pending = ClaimAsync(session, widgetId);
		if (pending.IsCompleted)
		{
			return await FinishWholePressAsync(session, widgetId, triggerType, phases, pending);
		}

		// Never awaited on the report: the tile's tree may arrive on the same serial plugin connection.
		_ = FinishWholePressAsync(session, widgetId, triggerType, phases, pending);
		return DeviceInteractionOutcome.Accepted;
	}

	private async Task<DeviceInteractionOutcome> FinishWholePressAsync(
		DeviceSurfaceSession session,
		string widgetId,
		string triggerType,
		string[] phases,
		Task<DevicePressClaim> pending)
	{
		await using var claim = await pending;
		if (_lockState.IsLocked)
		{
			return DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.HostLocked);
		}

		if (!claim.TakesPress || session.OwningFolderIdOf(widgetId) is null)
		{
			return await ExecuteTriggerAsync(session, widgetId, triggerType, claim);
		}

		foreach (var phase in phases)
		{
			claim.Dispatch(phase);
		}

		return DeviceInteractionOutcome.Accepted;
	}

	public bool HasDoubleTapFlow(DeviceSurfaceSession session, string widgetId)
	{
		var type = session.LastPushed?.Widgets
			.FirstOrDefault(widget => string.Equals(widget.Id, widgetId, StringComparison.Ordinal))
			?.Type;
		if (type is null
			|| string.Equals(type, WidgetTypeIds.Slider, StringComparison.Ordinal)
			|| !WidgetTypeIds.BuiltIn.Contains(type, StringComparer.Ordinal)
			|| session.ProfileId is not { } profileId
			|| session.OwningFolderIdOf(widgetId) is not { } folderId)
		{
			return false;
		}

		var widget = _profiles
			.GetFoldersForProfile(profileId)
			.FirstOrDefault(folder => string.Equals(folder.Id, folderId, StringComparison.Ordinal))
			?
			.Widgets.FirstOrDefault(candidate => string.Equals(candidate.Id, widgetId, StringComparison.Ordinal));

		return widget is not null && WidgetFlowsJson.HasRunnableFlow(widget.Data, WidgetTriggerTypes.DoublePress);
	}

	private static DeviceSurfacePressTracker Presses(DeviceSurfaceSession session)
	{
		return session.Presses ?? throw new InvalidOperationException("The session has no press tracker.");
	}

	// Must equal the box a client lays the tile out in, or a hardware press claims a layout the tile does not show.
	internal static double SpanInCells(int span, int spacing)
	{
		return span + Math.Max(0, span - 1) * spacing / UiLength.Cell;
	}

	private sealed class AnalogDrag
	{
		private double? _next;
		private DateTimeOffset _lastReportAt;
		private TaskCompletionSource _woken = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public bool HasPending => _next is not null;

		public void Report(double position, DateTimeOffset at)
		{
			_next = position;
			_lastReportAt = at;
			_woken.TrySetResult();
		}

		public (double? Position, DateTimeOffset LastReportAt, Task Woken) Take()
		{
			var position = _next;
			_next = null;
			_woken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			return (position, _lastReportAt, _woken.Task);
		}
	}
}
