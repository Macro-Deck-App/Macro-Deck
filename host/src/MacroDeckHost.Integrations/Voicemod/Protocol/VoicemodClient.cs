using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;
using MacroDeck.Sdk.Logging;
using Serilog;

namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal sealed class VoicemodClient : IVoicemodClient
{
	internal const int MaxMessageBytes = 16 * 1024 * 1024;

	internal const string RegisterAction = "registerClient";

	// The Control API has no discovery: Voicemod listens on the first free port of this fixed list.
	internal static readonly IReadOnlyList<int> DefaultPorts =
		[59129, 20000, 39273, 42152, 43782, 46667, 35679, 37170, 38501, 33952, 30546];

	private static readonly ILogger _logger =
		IntegrationLog.For<VoicemodClient>(VoicemodIntegration.IntegrationId);

	private static readonly TimeSpan _defaultPortTimeout = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _defaultRegistrationTimeout = TimeSpan.FromSeconds(5);

	private readonly Func<Uri, CancellationToken, Task<WebSocket>> _connector;
	private readonly IReadOnlyList<int> _ports;
	private readonly TimeSpan _portTimeout;
	private readonly TimeSpan _registrationTimeout;
	private readonly SemaphoreSlim _sendLock = new(1, 1);
	private readonly CancellationTokenSource _cts = new();

	private readonly TaskCompletionSource<int?> _registration =
		new(TaskCreationOptions.RunContinuationsAsynchronously);

	private WebSocket? _socket;
	private Task? _readLoop;
	private int _disconnectRaised;
	private volatile bool _registered;
	private bool _disposed;

	public VoicemodClient()
		: this(ConnectClientWebSocketAsync, DefaultPorts)
	{
	}

	internal VoicemodClient(
		Func<Uri, CancellationToken, Task<WebSocket>> connector,
		IReadOnlyList<int> ports,
		TimeSpan? portTimeout = null,
		TimeSpan? registrationTimeout = null)
	{
		_connector = connector;
		_ports = ports;
		_portTimeout = portTimeout ?? _defaultPortTimeout;
		_registrationTimeout = registrationTimeout ?? _defaultRegistrationTimeout;
	}

	public event EventHandler<VoicemodMessage>? MessageReceived;

	public event EventHandler<string?>? Disconnected;

	public bool IsConnected => _registered && _socket?.State == WebSocketState.Open;

	public async Task ConnectAsync(string clientKey, CancellationToken cancellationToken)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (_socket is not null)
		{
			throw new InvalidOperationException("This Voicemod client already ran a session.");
		}

		using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);
		var socket = await OpenFirstPortAsync(linked.Token).ConfigureAwait(false);
		_socket = socket;
		_readLoop = Task.Run(() => ReadLoopAsync(socket, _cts.Token), CancellationToken.None);

		await SendCoreAsync(socket,
				RegisterAction,
				new Dictionary<string, object?>(StringComparer.Ordinal) { ["clientKey"] = clientKey },
				linked.Token)
			.ConfigureAwait(false);

		int? code;
		try
		{
			code = await _registration.Task.WaitAsync(_registrationTimeout, linked.Token).ConfigureAwait(false);
		}
		catch (TimeoutException ex)
		{
			throw new VoicemodUnavailableException("Voicemod did not answer the client registration.", ex);
		}

		if (code != 200)
		{
			throw new VoicemodAuthenticationException(code);
		}

		_registered = true;
	}

	public Task SendAsync(
		string action,
		IReadOnlyDictionary<string, object?>? payload = null,
		CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		var socket = _socket;
		if (socket is null || !IsConnected)
		{
			throw new VoicemodUnavailableException($"Cannot send '{action}': not connected to Voicemod.");
		}

		return SendCoreAsync(socket, action, payload, cancellationToken);
	}

	public async Task DisconnectAsync()
	{
		var socket = _socket;
		if (socket is null)
		{
			return;
		}

		await _cts.CancelAsync().ConfigureAwait(false);

		try
		{
			if (socket.State == WebSocketState.Open)
			{
				using var closeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
				await socket
					.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, closeTimeout.Token)
					.ConfigureAwait(false);
			}
		}
		catch (Exception ex)
		{
			_logger.Debug(ex, "Error while closing the Voicemod socket");
		}

		if (_readLoop is { } loop)
		{
			try
			{
				await loop.ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				_logger.Debug(ex, "Voicemod read loop ended with an error");
			}
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		_cts.Cancel();
		_socket?.Dispose();
		_socket = null;
		_registration.TrySetCanceled();
		_sendLock.Dispose();
		_cts.Dispose();
		RaiseDisconnected("disposed");
	}

	internal static Uri BuildUri(int port)
	{
		return new Uri($"ws://localhost:{port.ToString(CultureInfo.InvariantCulture)}/v1/");
	}

	private static async Task<WebSocket> ConnectClientWebSocketAsync(Uri uri, CancellationToken cancellationToken)
	{
		var socket = IntegrationHttp.CreateWebSocket();
		try
		{
			await socket.ConnectAsync(uri, cancellationToken).ConfigureAwait(false);
			return socket;
		}
		catch
		{
			socket.Dispose();
			throw;
		}
	}

	private static int? ReadStatusCode(VoicemodMessage message)
	{
		var status = VoicemodJson.Property(message.Body, "status") ?? VoicemodJson.Property(message.Root, "status");
		if (status is not { } element)
		{
			return null;
		}

		var code = VoicemodJson.Property(element, "code") ?? element;
		return code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value) ? value : null;
	}

	private async Task<WebSocket> OpenFirstPortAsync(CancellationToken cancellationToken)
	{
		Exception? last = null;
		foreach (var port in _ports)
		{
			using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			attempt.CancelAfter(_portTimeout);
			try
			{
				return await _connector(BuildUri(port), attempt.Token).ConfigureAwait(false);
			}
			catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
			{
				last = ex;
			}
		}

		throw new VoicemodUnavailableException("Voicemod is not listening on any of its Control API ports.", last);
	}

	private async Task SendCoreAsync(
		WebSocket socket,
		string action,
		IReadOnlyDictionary<string, object?>? payload,
		CancellationToken cancellationToken)
	{
		var body = new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			["id"] = Guid.NewGuid().ToString(),
			["action"] = action,
			["payload"] = payload ?? new Dictionary<string, object?>()
		};
		var bytes = JsonSerializer.SerializeToUtf8Bytes(body);

		await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_sendLock.Release();
		}
	}

	private async Task ReadLoopAsync(WebSocket socket, CancellationToken cancellationToken)
	{
		var buffer = new byte[16384];
		using var message = new MemoryStream();
		string? reason = null;
		var skipping = false;

		try
		{
			while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
			{
				var result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
				if (result.MessageType == WebSocketMessageType.Close)
				{
					reason = result.CloseStatusDescription ?? "closed by Voicemod";
					break;
				}

				// One oversized reply (getMemes inlines every picture) must not take voices and switches offline.
				if (!skipping)
				{
					message.Write(buffer, 0, result.Count);
					if (message.Length > MaxMessageBytes)
					{
						skipping = true;
						message.SetLength(0);
						_logger.Warning("Skipped a Voicemod message larger than {Limit} bytes", MaxMessageBytes);
					}
				}

				if (!result.EndOfMessage)
				{
					continue;
				}

				if (skipping)
				{
					skipping = false;
					continue;
				}

				Dispatch(new ReadOnlyMemory<byte>(message.GetBuffer(), 0, (int)message.Length));
				message.SetLength(0);
			}
		}
		catch (OperationCanceledException)
		{
			reason = "disconnected";
		}
		catch (Exception ex)
		{
			reason = ex.Message;
			_logger.Debug(ex, "Voicemod read loop failed");
		}

		_registered = false;
		_registration.TrySetException(
			new VoicemodUnavailableException($"Voicemod closed the connection: {reason ?? "unknown"}"));
		RaiseDisconnected(reason);
	}

	private void Dispatch(ReadOnlyMemory<byte> payload)
	{
		var message = VoicemodMessage.Parse(payload);
		if (message is null)
		{
			_logger.Debug("Discarded a malformed Voicemod message");
			return;
		}

		if (string.Equals(message.Type, RegisterAction, StringComparison.Ordinal))
		{
			_registration.TrySetResult(ReadStatusCode(message));
			return;
		}

		try
		{
			MessageReceived?.Invoke(this, message);
		}
		catch (Exception ex)
		{
			_logger.Warning(ex, "Voicemod message handler failed for {Type}", message.Type);
		}
	}

	private void RaiseDisconnected(string? reason)
	{
		if (Interlocked.Exchange(ref _disconnectRaised, 1) == 0)
		{
			Disconnected?.Invoke(this, reason);
		}
	}
}
