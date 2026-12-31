using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MacroDeckHost.Tests.UnitTests.Adb;

internal sealed class FakeAdbServer : IAsyncDisposable
{
	private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
	private readonly CancellationTokenSource _stopping = new();
	private readonly ConcurrentQueue<string> _requests = new();
	private readonly Task _accepting;
	private int _stdinClosed;

	public FakeAdbServer()
	{
		_listener.Start();
		Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
		_accepting = AcceptAsync();
	}

	public int Port { get; }

	public HashSet<string> Serials { get; } = new(StringComparer.Ordinal);

	public string Features { get; set; } = "shell_v2,cmd";

	public string StandardOutput { get; set; } = string.Empty;

	public string StandardError { get; set; } = string.Empty;

	public byte ExitCode { get; set; }

	public bool NeverAnswerShell { get; set; }

	public bool SpeaksAnotherProtocol { get; set; }

	public IReadOnlyList<string> Requests => [.. _requests];

	public bool StandardInputClosed => Volatile.Read(ref _stdinClosed) == 1;

	public async ValueTask DisposeAsync()
	{
		await _stopping.CancelAsync();
		try
		{
			await _accepting;
		}
		catch (Exception ex) when (ex is OperationCanceledException or SocketException)
		{
		}

		// Only after the loop ended: accepting on a stopped listener throws an InvalidOperationException.
		_listener.Stop();
		_stopping.Dispose();
	}

	private async Task AcceptAsync()
	{
		while (true)
		{
			var client = await _listener.AcceptTcpClientAsync(_stopping.Token);
			_ = ServeAsync(client);
		}
	}

	private async Task ServeAsync(TcpClient client)
	{
		using var owned = client;
		try
		{
			var stream = client.GetStream();
			while (true)
			{
				var request = await ReadRequestAsync(stream);
				_requests.Enqueue(request);
				if (SpeaksAnotherProtocol)
				{
					await stream.WriteAsync("HTTP/1.1 400 Bad Request"u8.ToArray(), _stopping.Token);
					return;
				}

				if (request.StartsWith("host-serial:", StringComparison.Ordinal))
				{
					var serial = request.Split(':')[1];
					await AnswerAsync(stream, serial, Features);
					return;
				}

				if (request.StartsWith("host:transport:", StringComparison.Ordinal))
				{
					var serial = request["host:transport:".Length..];
					if (!await AnswerAsync(stream, serial, null))
					{
						return;
					}

					continue;
				}

				await stream.WriteAsync("OKAY"u8.ToArray(), _stopping.Token);
				if (request.StartsWith("shell,v2,raw:", StringComparison.Ordinal))
				{
					await ServeShellV2Async(stream);
				}
				else if (request.StartsWith("shell:", StringComparison.Ordinal))
				{
					await stream.WriteAsync(Encoding.UTF8.GetBytes(StandardOutput), _stopping.Token);
				}

				return;
			}
		}
		catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException)
		{
		}
	}

	private async Task ServeShellV2Async(NetworkStream stream)
	{
		var header = new byte[5];
		await stream.ReadExactlyAsync(header, _stopping.Token);
		if (header[0] == 4 && BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(1)) == 0)
		{
			Volatile.Write(ref _stdinClosed, 1);
		}

		if (NeverAnswerShell)
		{
			await Task.Delay(Timeout.Infinite, _stopping.Token);
		}

		await WritePacketAsync(stream, 1, Encoding.UTF8.GetBytes(StandardOutput));
		await WritePacketAsync(stream, 2, Encoding.UTF8.GetBytes(StandardError));
		await WritePacketAsync(stream, 3, [ExitCode]);
	}

	private async Task<bool> AnswerAsync(NetworkStream stream, string serial, string? payload)
	{
		if (!Serials.Contains(serial))
		{
			await stream.WriteAsync(Encoding.ASCII.GetBytes("FAIL" + Prefixed($"device '{serial}' not found")),
				_stopping.Token);
			return false;
		}

		await stream.WriteAsync(Encoding.ASCII.GetBytes("OKAY" + (payload is null ? string.Empty : Prefixed(payload))),
			_stopping.Token);
		return true;
	}

	private async Task<string> ReadRequestAsync(NetworkStream stream)
	{
		var prefix = new byte[4];
		await stream.ReadExactlyAsync(prefix, _stopping.Token);
		var payload = new byte[int.Parse(Encoding.ASCII.GetString(prefix),
			NumberStyles.AllowHexSpecifier,
			CultureInfo.InvariantCulture)];
		await stream.ReadExactlyAsync(payload, _stopping.Token);
		return Encoding.UTF8.GetString(payload);
	}

	private async Task WritePacketAsync(NetworkStream stream, byte id, byte[] payload)
	{
		var header = new byte[5];
		header[0] = id;
		BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(1), payload.Length);
		await stream.WriteAsync(header, _stopping.Token);
		await stream.WriteAsync(payload, _stopping.Token);
	}

	private static string Prefixed(string text)
	{
		return text.Length.ToString("x4", CultureInfo.InvariantCulture) + text;
	}
}
