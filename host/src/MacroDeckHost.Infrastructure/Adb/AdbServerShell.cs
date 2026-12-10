using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MacroDeckHost.Infrastructure.Adb;

internal sealed record AdbServerShellResult(int ExitCode, string StandardOutput, string StandardError, bool Truncated);

internal sealed class AdbServerShell
{
	public const int DefaultPort = 5037;

	private const string PortVariable = "ANDROID_ADB_SERVER_PORT";
	private const string ShellV2Feature = "shell_v2";
	private const int StatusLength = 4;
	private const int PacketHeaderLength = 5;
	private const byte StandardOutputPacket = 1;
	private const byte StandardErrorPacket = 2;
	private const byte ExitPacket = 3;
	private const byte CloseStandardInputPacket = 4;

	private readonly int _port;

	public AdbServerShell(int port)
	{
		_port = port;
	}

	public static int ResolvePort(Func<string, string?> environment)
	{
		return int.TryParse(environment(PortVariable), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
			&& port is > 0 and <= IPEndPoint.MaxPort
				? port
				: DefaultPort;
	}

	public static bool Handles(IReadOnlyList<string> arguments)
	{
		return TryParse(arguments, out _, out _, out _);
	}

	public async Task<AdbServerShellResult?> RunAsync(
		IReadOnlyList<string> arguments,
		int maxChars,
		CancellationToken cancellationToken)
	{
		if (!TryParse(arguments, out var serial, out var shellCommand, out var rebootService))
		{
			return null;
		}

		try
		{
			return rebootService is not null
				? await RunServiceAsync(serial, rebootService, false, maxChars, cancellationToken)
				: await RunShellAsync(serial, shellCommand!, maxChars, cancellationToken);
		}
		catch (Exception ex) when (ex is SocketException or IOException or InvalidDataException)
		{
			return null;
		}
	}

	private static bool TryParse(
		IReadOnlyList<string> arguments,
		out string serial,
		out string? shellCommand,
		out string? rebootService)
	{
		serial = string.Empty;
		shellCommand = null;
		rebootService = null;
		if (arguments.Count is < 3 or > 4 || arguments[0] != "-s")
		{
			return false;
		}

		serial = arguments[1];
		switch (arguments[2])
		{
			case "shell" when arguments.Count == 4:
				shellCommand = arguments[3];
				return true;
			case "reboot" when arguments.Count == 3:
				rebootService = "reboot:";
				return true;
			case "reboot" when arguments[3] is "recovery" or "bootloader":
				rebootService = $"reboot:{arguments[3]}";
				return true;
			default:
				return false;
		}
	}

	private async Task<AdbServerShellResult> RunShellAsync(
		string serial,
		string command,
		int maxChars,
		CancellationToken cancellationToken)
	{
		string? features;
		using (var client = await ConnectAsync(cancellationToken))
		{
			var stream = client.GetStream();
			await SendAsync(stream, $"host-serial:{serial}:features", cancellationToken);
			if (await ReadFailureAsync(stream, cancellationToken) is { } failure)
			{
				return Failed(failure);
			}

			features = await ReadLengthPrefixedAsync(stream, cancellationToken);
		}

		return features.Split(',').Contains(ShellV2Feature, StringComparer.Ordinal)
			? await RunServiceAsync(serial, $"shell,v2,raw:{command}", true, maxChars, cancellationToken)
			: await RunServiceAsync(serial, $"shell:{command}", false, maxChars, cancellationToken);
	}

	private async Task<AdbServerShellResult> RunServiceAsync(
		string serial,
		string service,
		bool packets,
		int maxChars,
		CancellationToken cancellationToken)
	{
		using var client = await ConnectAsync(cancellationToken);
		var stream = client.GetStream();
		await SendAsync(stream, $"host:transport:{serial}", cancellationToken);
		if (await ReadFailureAsync(stream, cancellationToken) is { } transportFailure)
		{
			return Failed(transportFailure);
		}

		await SendAsync(stream, service, cancellationToken);
		if (await ReadFailureAsync(stream, cancellationToken) is { } serviceFailure)
		{
			return Failed(serviceFailure);
		}

		var output = new BoundedText(maxChars);
		var error = new BoundedText(maxChars);
		var exitCode = 0;
		if (packets)
		{
			exitCode = await ReadPacketsAsync(stream, output, error, cancellationToken);
		}
		else
		{
			await ReadToEndAsync(stream, output, cancellationToken);
		}

		return new AdbServerShellResult(exitCode,
			output.ToString(),
			error.ToString(),
			output.Truncated || error.Truncated);
	}

	private static async Task<int> ReadPacketsAsync(
		NetworkStream stream,
		BoundedText output,
		BoundedText error,
		CancellationToken cancellationToken)
	{
		// Without this packet a command that reads stdin waits for input until the timeout.
		await stream.WriteAsync(new byte[] { CloseStandardInputPacket, 0, 0, 0, 0 }, cancellationToken);

		var header = new byte[PacketHeaderLength];
		var buffer = new byte[8192];
		while (true)
		{
			var headerRead = await stream.ReadAtLeastAsync(header, header.Length, false, cancellationToken);
			if (headerRead == 0)
			{
				return 1;
			}

			if (headerRead < header.Length)
			{
				throw new EndOfStreamException();
			}

			var remaining = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(1));
			if (remaining < 0)
			{
				throw new InvalidDataException();
			}

			int? exitCode = null;
			while (remaining > 0)
			{
				var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, remaining)),
					cancellationToken);
				if (read == 0)
				{
					throw new EndOfStreamException();
				}

				remaining -= read;
				switch (header[0])
				{
					case StandardOutputPacket:
						output.Append(buffer.AsSpan(0, read));
						break;
					case StandardErrorPacket:
						error.Append(buffer.AsSpan(0, read));
						break;
					case ExitPacket:
						exitCode ??= buffer[0];
						break;
				}
			}

			if (exitCode is { } code)
			{
				return code;
			}
		}
	}

	private static async Task ReadToEndAsync(
		NetworkStream stream,
		BoundedText output,
		CancellationToken cancellationToken)
	{
		var buffer = new byte[8192];
		int read;
		while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
		{
			output.Append(buffer.AsSpan(0, read));
		}
	}

	private async Task<TcpClient> ConnectAsync(CancellationToken cancellationToken)
	{
		var client = new TcpClient();
		try
		{
			await client.ConnectAsync(IPAddress.Loopback, _port, cancellationToken);
			return client;
		}
		catch
		{
			client.Dispose();
			throw;
		}
	}

	private static async Task SendAsync(NetworkStream stream, string request, CancellationToken cancellationToken)
	{
		var payload = Encoding.UTF8.GetBytes(request);
		var prefix = Encoding.ASCII.GetBytes(payload.Length.ToString("x4", CultureInfo.InvariantCulture));
		await stream.WriteAsync(prefix, cancellationToken);
		await stream.WriteAsync(payload, cancellationToken);
	}

	private static async Task<string?> ReadFailureAsync(NetworkStream stream, CancellationToken cancellationToken)
	{
		var status = new byte[StatusLength];
		await stream.ReadExactlyAsync(status, cancellationToken);
		return Encoding.ASCII.GetString(status) switch
		{
			"OKAY" => null,
			"FAIL" => await ReadLengthPrefixedAsync(stream, cancellationToken),
			_ => throw new InvalidDataException()
		};
	}

	private static async Task<string> ReadLengthPrefixedAsync(NetworkStream stream, CancellationToken cancellationToken)
	{
		var prefix = new byte[StatusLength];
		await stream.ReadExactlyAsync(prefix, cancellationToken);
		if (!int.TryParse(Encoding.ASCII.GetString(prefix),
			NumberStyles.AllowHexSpecifier,
			CultureInfo.InvariantCulture,
			out var length))
		{
			throw new InvalidDataException();
		}

		var payload = new byte[length];
		await stream.ReadExactlyAsync(payload, cancellationToken);
		return Encoding.UTF8.GetString(payload);
	}

	private static AdbServerShellResult Failed(string message)
	{
		return new AdbServerShellResult(1, string.Empty, message, false);
	}

	private sealed class BoundedText
	{
		private readonly StringBuilder _builder = new();
		private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
		private readonly int _maxChars;

		public BoundedText(int maxChars)
		{
			_maxChars = maxChars;
		}

		public bool Truncated { get; private set; }

		public void Append(ReadOnlySpan<byte> bytes)
		{
			var chars = new char[Encoding.UTF8.GetMaxCharCount(bytes.Length)];
			var count = _decoder.GetChars(bytes, chars, false);
			var room = _maxChars - _builder.Length;
			if (room > 0)
			{
				_builder.Append(chars, 0, Math.Min(count, room));
			}

			Truncated |= count > room;
		}

		public override string ToString()
		{
			return _builder.ToString();
		}
	}
}
