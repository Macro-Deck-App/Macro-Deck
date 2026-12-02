using System.Text.Json;
using MacroDeckHost.Application.Ui.Sessions;

namespace MacroDeckHost.Application.Devices.Surfaces;

public sealed class DevicePressClaim : IAsyncDisposable
{
	private readonly Lock _gate = new();
	private readonly IUiSessionBroker? _broker;
	private readonly string? _sessionId;
	private readonly JsonDocument? _tree;
	private readonly JsonElement? _claimant;
	private bool _disposed;
	private double? _lastAdjustLevel;

	private DevicePressClaim(
		IUiSessionBroker? broker,
		string? sessionId,
		JsonDocument? tree,
		JsonElement? claimant,
		bool absorbed)
	{
		_broker = broker;
		_sessionId = sessionId;
		_tree = tree;
		_claimant = claimant;
		Absorbed = absorbed;
	}

	public static DevicePressClaim None => new(null, null, null, null, false);

	public bool Absorbed { get; }

	public bool TakesPress => Absorbed || _claimant is not null;

	public static DevicePressClaim Absorbing(IUiSessionBroker? broker, string? sessionId)
	{
		return new DevicePressClaim(broker, sessionId, null, null, true);
	}

	public static DevicePressClaim From(
		IUiSessionBroker broker,
		string sessionId,
		JsonDocument tree,
		double? widthCells = null,
		double? heightCells = null)
	{
		var claim = UiActivationClaim.Of(tree.RootElement, widthCells, heightCells);
		if (claim.Claimant is { } node
			&& (!node.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String))
		{
			tree.Dispose();
			return Absorbing(broker, sessionId);
		}

		return new DevicePressClaim(broker, sessionId, tree, claim.Claimant, claim.Absorbed);
	}

	public void Dispatch(string triggerType)
	{
		lock (_gate)
		{
			DispatchLocked(triggerType);
		}
	}

	public void DispatchAnalog(double position, bool commit)
	{
		lock (_gate)
		{
			if (_claimant is not { } node || UiActivationClaim.AnalogEventFor(node, position, commit) is not { } analog)
			{
				return;
			}

			if (!commit)
			{
				if (analog.Level.Equals(_lastAdjustLevel))
				{
					return;
				}

				_lastAdjustLevel = analog.Level;
			}

			DispatchLocked(node, (analog.Name, analog.Level));
		}
	}

	private void DispatchLocked(string triggerType)
	{
		if (_claimant is { } node && UiActivationClaim.EventFor(node, triggerType) is { } uiEvent)
		{
			DispatchLocked(node, uiEvent);
		}
	}

	private void DispatchLocked(JsonElement node, (string Name, object? Payload) uiEvent)
	{
		if (_disposed || _tree is null || _broker is null || _sessionId is null)
		{
			return;
		}

		_broker.DispatchHostEvent(_sessionId,
			new UiSessionEventCommand
			{
				NodeId = node.GetProperty("id").GetString()!,
				Name = uiEvent.Name,
				Data = uiEvent.Payload is null
					? default
					: new UiRawJson(JsonSerializer.SerializeToUtf8Bytes(uiEvent.Payload)),
				Revision = _tree.RootElement.TryGetProperty("revision", out var revision)
					&& revision.TryGetInt32(out var value)
						? value
						: null
			});
	}

	public async ValueTask DisposeAsync()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
			_tree?.Dispose();
		}

		if (_broker is not null && _sessionId is not null)
		{
			// Queued behind any dispatch on the provider pump, so the last event still reaches the session.
			await _broker.CloseAsync(_sessionId, "The device press ended.", CancellationToken.None);
		}
	}
}
