using System.Collections.Concurrent;
using System.Text.Json;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

/// <summary>
/// Serves the synchronous members of <c>IDeckNavigator</c>, <c>IScriptApi</c> and <c>IWidgetApi</c>
/// from the host's last <c>host.state</c> push for each <see cref="HostApis"/> member, rather than a
/// blocking round trip: <c>GetFolders()</c>, <c>GetScripts()</c> and friends are synchronous SDK
/// contracts, and a <c>host.invoke</c> per call would either block a thread on an async round trip or
/// require making the SDK contract asynchronous, which is not this step's to do.
///
/// <para>
/// Before the first push for a given API, every reader gets an empty list (or <c>false</c> for
/// <c>Exists</c>) rather than throwing - the mirror of the host-side snapshot rule
/// <c>RemotePluginCapabilitySnapshot.Empty</c> applies for the opposite direction: a plugin that has
/// not yet heard from the host behaves as if the host has nothing to offer yet, not as if it is broken.
/// </para>
/// </summary>
internal sealed class HostStateCache
{
	private readonly ConcurrentDictionary<string, JsonElement?> _byApi = new(StringComparer.Ordinal);
	private readonly PluginConnectionState _connectionState;
	private readonly Lock _revisionGate = new();
	private readonly Dictionary<string, long> _lastRevisions = new(StringComparer.Ordinal);

	public HostStateCache(PluginConnectionState connectionState)
	{
		_connectionState = connectionState;
		connectionState.Connected += OnConnected;
	}

	/// <summary>
	/// Raised after a <c>host.state</c> push for <see cref="HostApis.Config" /> is applied -
	/// <see cref="Integrations.IntegrationLifecycleHostedService" /> is the subscriber, re-running every
	/// integration's <c>InitializeAsync</c> the same way it does for a non-resumed reconnect. This is the
	/// SDK-side half of closing issue #413's config-change gap: <c>config</c> carries no data of its own
	/// (see <see cref="HostStatePayload.Data" />'s "absent when the API has nothing to push"), so this
	/// push is purely the invalidation signal - the fresh values still come from the ordinary
	/// <c>host.invoke</c> round trip <c>InitializeAsync</c> already makes.
	/// </summary>
	public event Action? ConfigChanged;

	public event Action? DeckChanged;

	public event Action? AdbChanged;

	public event Action? EventBindingsChanged;

	public event Action? ColorsChanged;

	public event Action? BatteriesChanged;

	public event Action? CompanionDevicesChanged;

	public event Action? MusicPlayersChanged;

	public event Action? LocaleChanged;

	public event Action? KeyboardLayoutChanged;

	public event Action? ThemeChanged;

	public event Action? WidgetsChanged;

	/// <summary>Applies one <c>host.state</c> push, replacing whatever was cached for its API.</summary>
	public void Apply(ProtocolEnvelope envelope)
	{
		var payload = envelope.Payload?.Deserialize<HostStatePayload>(PluginProtocolJson.Options);
		if (payload?.Api is not { Length: > 0 } api)
		{
			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Deck, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				DeckChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Colors, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				ColorsChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Batteries, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				BatteriesChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.CompanionDevices, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				CompanionDevicesChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.MusicPlayers, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				MusicPlayersChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Locale, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				LocaleChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.KeyboardLayout, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				KeyboardLayoutChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Theme, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				ThemeChanged?.Invoke();
			}

			return;
		}

		if (string.Equals(api, Protocol.Callbacks.HostApis.Adb, StringComparison.Ordinal))
		{
			if (ApplyRevisioned(api, payload.Data))
			{
				AdbChanged?.Invoke();
			}

			return;
		}

		_byApi[api] = payload.Data;

		if (string.Equals(api, Protocol.Callbacks.HostApis.Config, StringComparison.Ordinal))
		{
			ConfigChanged?.Invoke();
		}
		else if (string.Equals(api, Protocol.Callbacks.HostApis.EventBindings, StringComparison.Ordinal))
		{
			EventBindingsChanged?.Invoke();
		}
		else if (string.Equals(api, Protocol.Callbacks.HostApis.Widgets, StringComparison.Ordinal))
		{
			WidgetsChanged?.Invoke();
		}
	}

	/// <summary>The last pushed list for <paramref name="api"/>, or empty when nothing has been pushed
	/// (or the host pushed nothing) yet.</summary>
	public IReadOnlyList<T> GetList<T>(string api)
	{
		return Get<List<T>>(api) ?? [];
	}

	/// <summary>
	/// The last pushed widgets list, reverse-mapped from whichever wire shape the negotiated protocol
	/// version pushes - <see cref="WidgetTargetInfoDtoV1" /> or <see cref="WidgetTargetInfoDtoV2" />. A
	/// v1 payload carries no state list, so it yields a <see cref="WidgetTargetInfo" /> with empty
	/// <see cref="WidgetTargetInfo.States" /> and only the deprecated
	/// <see cref="WidgetTargetInfo.HasOnOffStates" /> set - the mirror of the host's own
	/// <c>WidgetStateWireCompatibility</c>.
	/// </summary>
	public IReadOnlyList<WidgetTargetInfo> GetWidgets()
	{
		if (_connectionState.NegotiatedVersion is >= 2)
		{
			return [.. GetList<WidgetTargetInfoDtoV2>(Protocol.Callbacks.HostApis.Widgets).Select(ToWidgetTargetInfo)];
		}

		return [.. GetList<WidgetTargetInfoDtoV1>(Protocol.Callbacks.HostApis.Widgets).Select(ToWidgetTargetInfo)];
	}

	private static WidgetTargetInfo ToWidgetTargetInfo(WidgetTargetInfoDtoV1 dto)
		=> new()
		{
			Id = dto.Id,
			Label = dto.Label,
			Location = dto.Location,
			Type = dto.Type,
#pragma warning disable CS0618 // v1 carries only the collapsed flag - the reverse of the same compatibility shim the host applies on the way out.
			HasOnOffStates = dto.HasOnOffStates,
#pragma warning restore CS0618
			States = [],
			AppearanceProperties = [.. dto.AppearanceProperties.Select(property => (WidgetAppearanceProperty)property)]
		};

	private static WidgetTargetInfo ToWidgetTargetInfo(WidgetTargetInfoDtoV2 dto)
	{
		return new WidgetTargetInfo
		{
			Id = dto.Id,
			Label = dto.Label,
			Location = dto.Location,
			Type = dto.Type,
			States = [.. dto.States.Select(state => new WidgetStateInfo(state.Id, state.Label))],
			CurrentStateId = dto.CurrentStateId,
			AppearanceProperties = [.. dto.AppearanceProperties.Select(property => (WidgetAppearanceProperty)property)]
		};
	}

	/// <summary>The last pushed state for <paramref name="api"/>, deserialized as <typeparamref name="T"/>,
	/// or the type's default when nothing has been pushed yet - used by an API whose pushed shape is not
	/// a bare list, e.g. <c>deck</c>, which pushes both folders and profiles together.</summary>
	public T? Get<T>(string api)
	{
		if (!_byApi.TryGetValue(api, out var data) || data is not { } element)
		{
			return default;
		}

		try
		{
			return element.Deserialize<T>(PluginProtocolJson.Options);
		}
		catch (JsonException)
		{
			return default;
		}
	}

	private bool ApplyRevisioned(string api, JsonElement? data)
	{
		long revision;
		try
		{
			revision = data?.Deserialize<RevisionOnly>(PluginProtocolJson.Options)?.Revision ?? 0;
		}
		catch (JsonException)
		{
			revision = 0;
		}

		lock (_revisionGate)
		{
			// Revision 0 comes from a host that predates revisions, which has no push order to protect.
			if (revision > 0)
			{
				if (revision <= _lastRevisions.GetValueOrDefault(api))
				{
					return false;
				}

				_lastRevisions[api] = revision;
			}

			_byApi[api] = data;
		}

		return true;
	}

	private sealed record RevisionOnly(long Revision);

	// A new session may face a restarted host, whose revisions count from 1 again.
	private void OnConnected(object? sender, PluginConnectedEventArgs e)
	{
		if (e.Resumed)
		{
			return;
		}

		lock (_revisionGate)
		{
			_lastRevisions.Clear();
		}
	}
}
