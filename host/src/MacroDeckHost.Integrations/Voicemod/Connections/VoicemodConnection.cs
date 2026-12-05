using System.Collections.Concurrent;
using System.Security.Cryptography;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Integrations.Voicemod.State;
using Serilog;

namespace MacroDeckHost.Integrations.Voicemod.Connections;

internal enum VoicemodToggleOutcome
{
	Done,
	NotConnected,
	StateUnknown
}

internal sealed record VoicemodIcon(string Version, string MediaType, byte[] Data);

internal sealed class VoicemodConnection : IDisposable
{
	private static readonly ILogger _logger =
		IntegrationLog.For<VoicemodConnection>(VoicemodIntegration.IntegrationId);

	private static readonly TimeSpan _maxReconnectDelay = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan _iconRetryDelay = TimeSpan.FromSeconds(60);

	private readonly Func<IVoicemodClient> _clientFactory;
	private readonly string _clientKey;
	private readonly TimeSpan _reconnectDelay;
	private readonly TimeSpan _statusTimeout;
	private readonly Action? _onStateChanged;
	private readonly Action? _onIconReady;
	private readonly TimeProvider _time;
	private readonly CancellationTokenSource _cts = new();
	private readonly Lock _gate = new();
	private readonly ConcurrentDictionary<string, IconEntry> _icons = new(StringComparer.Ordinal);

	private IVoicemodClient? _client;
	private VoicemodState _state = VoicemodState.Disconnected;
	private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private int _voicesVersion;
	private int _soundsVersion;
	private int _failures;
	private bool _disposed;

	internal VoicemodConnection(
		Func<IVoicemodClient> clientFactory,
		string clientKey,
		Action? onStateChanged = null,
		Action? onIconReady = null,
		TimeSpan? reconnectDelay = null,
		TimeSpan? statusTimeout = null,
		TimeProvider? time = null)
	{
		_clientFactory = clientFactory;
		_clientKey = clientKey;
		_onStateChanged = onStateChanged;
		_onIconReady = onIconReady;
		_reconnectDelay = reconnectDelay ?? TimeSpan.FromSeconds(5);
		_statusTimeout = statusTimeout ?? TimeSpan.FromSeconds(2);
		_time = time ?? TimeProvider.System;
	}

	public VoicemodState State
	{
		get
		{
			lock (_gate)
			{
				return _state;
			}
		}
	}

	public bool IsConnected => State.IsConnected;

	public bool NeedsAuthentication { get; private set; }

	public void Start()
	{
		_ = Task.Run(() => PumpAsync(_cts.Token), CancellationToken.None);
	}

	public Task<bool> LoadVoiceAsync(string voiceId, CancellationToken cancellationToken)
	{
		return TrySendAsync("loadVoice",
			new Dictionary<string, object?>(StringComparer.Ordinal) { ["voiceID"] = voiceId },
			cancellationToken);
	}

	public Task<bool> SelectRandomVoiceAsync(string mode, CancellationToken cancellationToken)
	{
		return TrySendAsync("selectRandomVoice",
			new Dictionary<string, object?>(StringComparer.Ordinal) { ["mode"] = mode },
			cancellationToken);
	}

	public Task<bool> PlaySoundAsync(string soundId, CancellationToken cancellationToken)
	{
		return TrySendAsync("playMeme",
			new Dictionary<string, object?>(StringComparer.Ordinal) { ["FileName"] = soundId, ["IsKeyDown"] = true },
			cancellationToken);
	}

	public Task<bool> StopAllSoundsAsync(CancellationToken cancellationToken)
	{
		return TrySendAsync("stopAllMemeSounds", null, cancellationToken);
	}

	public async Task<VoicemodToggleOutcome> SetToggleAsync(
		VoicemodToggle toggle,
		bool? target,
		CancellationToken cancellationToken)
	{
		var protocol = VoicemodToggleProtocol.For(toggle);
		if (!IsConnected)
		{
			return VoicemodToggleOutcome.NotConnected;
		}

		if (target is { } wanted)
		{
			var current = State.Get(toggle);
			if (current is null)
			{
				await TrySendAsync(protocol.StatusAction, null, cancellationToken).ConfigureAwait(false);
				current = (await WaitForAsync(state => state.Get(toggle) is not null, _statusTimeout, cancellationToken)
						.ConfigureAwait(false))
					.Get(toggle);
			}

			if (current is null)
			{
				return VoicemodToggleOutcome.StateUnknown;
			}

			if (current == wanted)
			{
				return VoicemodToggleOutcome.Done;
			}
		}

		return await TrySendAsync(protocol.ToggleAction, null, cancellationToken).ConfigureAwait(false)
			? VoicemodToggleOutcome.Done
			: VoicemodToggleOutcome.NotConnected;
	}

	public async Task<VoicemodState> RefreshCatalogAsync(TimeSpan timeout, CancellationToken cancellationToken)
	{
		if (!IsConnected)
		{
			return State;
		}

		int voices;
		int sounds;
		lock (_gate)
		{
			voices = _voicesVersion;
			sounds = _soundsVersion;
		}

		await TrySendAsync("getVoices", null, cancellationToken).ConfigureAwait(false);
		await TrySendAsync("getAllSoundboard", null, cancellationToken).ConfigureAwait(false);
		return await WaitForAsync(_ => _voicesVersion != voices && _soundsVersion != sounds, timeout, cancellationToken)
			.ConfigureAwait(false);
	}

	public VoicemodIcon? TryGetIcon(VoicemodSound sound)
	{
		if (string.IsNullOrEmpty(sound.BitmapChecksum))
		{
			return null;
		}

		var key = IconKey(sound.Id, sound.BitmapChecksum);
		if (_icons.TryGetValue(key, out var entry) && entry.Icon is { } icon)
		{
			return icon;
		}

		if (IsConnected
			&& (entry is null || !entry.Answered && _time.GetUtcNow() - entry.RequestedAt >= _iconRetryDelay))
		{
			_icons[key] = new IconEntry(null, false, _time.GetUtcNow());
			_ = TrySendAsync("getBitmap",
				new Dictionary<string, object?>(StringComparer.Ordinal) { ["memeId"] = sound.Id },
				CancellationToken.None);
		}

		return null;
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		_cts.Cancel();
		_client?.Dispose();
		_client = null;
		Update(_ => VoicemodState.Disconnected);
		_cts.Dispose();
	}

	private static string IconKey(string soundId, string checksum)
	{
		return soundId + "|" + checksum;
	}

	private async Task<VoicemodState> WaitForAsync(
		Func<VoicemodState, bool> predicate,
		TimeSpan timeout,
		CancellationToken cancellationToken)
	{
		var deadline = _time.GetUtcNow() + timeout;
		while (true)
		{
			Task changed;
			VoicemodState state;
			lock (_gate)
			{
				state = _state;
				changed = _changed.Task;
				if (predicate(state))
				{
					return state;
				}
			}

			var remaining = deadline - _time.GetUtcNow();
			if (remaining <= TimeSpan.Zero)
			{
				return state;
			}

			try
			{
				await changed.WaitAsync(remaining, _time, cancellationToken).ConfigureAwait(false);
			}
			catch (TimeoutException)
			{
				return State;
			}
		}
	}

	private async Task<bool> TrySendAsync(
		string action,
		IReadOnlyDictionary<string, object?>? payload,
		CancellationToken cancellationToken)
	{
		var client = _client;
		if (client is null || !client.IsConnected)
		{
			return false;
		}

		try
		{
			await client.SendAsync(action, payload, cancellationToken).ConfigureAwait(false);
			return true;
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			_logger.Warning(ex, "Voicemod request {Action} failed", action);
			return false;
		}
	}

	private async Task PumpAsync(CancellationToken cancellationToken)
	{
		while (!cancellationToken.IsCancellationRequested)
		{
			try
			{
				await RunSessionAsync(cancellationToken).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				return;
			}
			catch (VoicemodAuthenticationException)
			{
				_logger.Warning("Voicemod rejected the configured API key; not reconnecting");
				NeedsAuthentication = true;
				_onStateChanged?.Invoke();
				return;
			}
			catch (Exception ex)
			{
				_logger.Debug(ex, "Voicemod session ended");
			}

			try
			{
				await Task.Delay(NextReconnectDelay(), _time, cancellationToken).ConfigureAwait(false);
			}
			catch (OperationCanceledException)
			{
				return;
			}
		}
	}

	private TimeSpan NextReconnectDelay()
	{
		var exponent = Math.Min(_failures++, 4);
		var delay = _reconnectDelay * Math.Pow(2, exponent);
		return delay < _maxReconnectDelay ? delay : _maxReconnectDelay;
	}

	private async Task RunSessionAsync(CancellationToken cancellationToken)
	{
		var client = _clientFactory();
		var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		void OnDisconnected(object? sender, string? reason)
		{
			closed.TrySetResult();
		}

		client.Disconnected += OnDisconnected;
		client.MessageReceived += OnMessage;
		_client = client;

		try
		{
			await client.ConnectAsync(_clientKey, cancellationToken).ConfigureAwait(false);
			NeedsAuthentication = false;
			_failures = 0;
			foreach (var (key, entry) in _icons)
			{
				if (entry.Icon is null)
				{
					_icons.TryRemove(key, out _);
				}
			}

			Update(state => state with { IsConnected = true });
			_logger.Information("Connected to Voicemod");

			string[] initial = ["getVoices", "getCurrentVoice", "getAllSoundboard"];
			foreach (var action in initial.Concat(VoicemodToggleProtocol.All.Select(toggle => toggle.StatusAction)))
			{
				await client.SendAsync(action, null, cancellationToken).ConfigureAwait(false);
			}

			await closed.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			client.MessageReceived -= OnMessage;
			client.Disconnected -= OnDisconnected;
			_client = null;
			Update(_ => VoicemodState.Disconnected);

			try
			{
				await client.DisconnectAsync().ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				_logger.Debug(ex, "Error while closing the Voicemod session");
			}

			client.Dispose();
		}
	}

	private void OnMessage(object? sender, VoicemodMessage message)
	{
		switch (message.Type)
		{
			case "getVoices":
				var voices = VoicemodCatalogReader.ReadVoices(message.Body);
				var current = VoicemodCatalogReader.ReadCurrentVoice(message);
				Update(state => state with { Voices = voices, CurrentVoiceId = current ?? state.CurrentVoiceId },
					() => _voicesVersion++);
				return;
			case "getCurrentVoice" or "voiceChangedEvent" or "voiceLoadedEvent":
				if (VoicemodCatalogReader.ReadCurrentVoice(message) is { } voiceId)
				{
					Update(state => state with { CurrentVoiceId = voiceId });
				}

				return;
			case "getAllSoundboard":
				var sounds = VoicemodCatalogReader.ReadSounds(message.Body);
				Update(state => state with { Sounds = sounds }, () => _soundsVersion++);
				return;
			case "getBitmap":
				StoreIcon(message);
				return;
		}

		foreach (var protocol in VoicemodToggleProtocol.All)
		{
			var value = protocol.ValueTypes.Contains(message.Type, StringComparer.Ordinal)
				? VoicemodJson.Boolean(message.Body, "value")
				: protocol.EnabledEvents.Contains(message.Type, StringComparer.Ordinal)
					? true
					: protocol.DisabledEvents.Contains(message.Type, StringComparer.Ordinal)
						? false
						: null;
			if (value is not null)
			{
				Update(state => state.With(protocol.Toggle, value));
				return;
			}
		}
	}

	private void StoreIcon(VoicemodMessage message)
	{
		if (VoicemodCatalogReader.ReadSoundBitmap(message.Body) is not { } bitmap)
		{
			return;
		}

		var prefix = bitmap.MemeId + "|";
		var stored = false;
		foreach (var (key, entry) in _icons)
		{
			if (!key.StartsWith(prefix, StringComparison.Ordinal) || entry.Answered)
			{
				continue;
			}

			var icon = ToIcon(bitmap.Image);
			_icons[key] = new IconEntry(icon, true, entry.RequestedAt);
			stored |= icon is not null;
		}

		if (stored)
		{
			_onIconReady?.Invoke();
		}
	}

	private static VoicemodIcon? ToIcon(byte[]? data)
	{
		if (data is null || VoicemodImageFormat.Sniff(data) is not { } mediaType)
		{
			return null;
		}

		return new VoicemodIcon(Convert.ToHexString(SHA256.HashData(data))[..16], mediaType, data);
	}

	private void Update(Func<VoicemodState, VoicemodState> change, Action? alsoUnderLock = null)
	{
		TaskCompletionSource changed;
		lock (_gate)
		{
			_state = change(_state);
			alsoUnderLock?.Invoke();
			changed = _changed;
			_changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		}

		changed.TrySetResult();
		_onStateChanged?.Invoke();
	}

	private sealed record IconEntry(VoicemodIcon? Icon, bool Answered, DateTimeOffset RequestedAt);
}
