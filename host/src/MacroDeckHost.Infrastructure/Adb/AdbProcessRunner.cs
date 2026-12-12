using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Platform.Applications;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Adb;

internal sealed record AdbProcessResult(
	bool Started,
	int ExitCode,
	string StandardOutput,
	string StandardError,
	bool TimedOut);

internal sealed record AdbBoundedResult(
	bool Started,
	int ExitCode,
	string StandardOutput,
	string StandardError,
	bool TimedOut,
	bool Truncated);

internal sealed record AdbBinaryResult(
	bool Started,
	int ExitCode,
	byte[] StandardOutput,
	string StandardError,
	bool TimedOut);

internal interface IAdbProcessRunner
{
	Task<AdbProcessResult> RunAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		CancellationToken cancellationToken);

	Task<AdbBinaryResult> RunBinaryAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		CancellationToken cancellationToken);

	async Task<AdbBoundedResult> RunBoundedAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		int maxChars,
		CancellationToken cancellationToken)
	{
		var result = await RunAsync(executablePath, arguments, timeout, cancellationToken);
		var truncated = result.StandardOutput.Length > maxChars || result.StandardError.Length > maxChars;
		return new AdbBoundedResult(result.Started,
			result.ExitCode,
			result.StandardOutput.Length > maxChars ? result.StandardOutput[..maxChars] : result.StandardOutput,
			result.StandardError.Length > maxChars ? result.StandardError[..maxChars] : result.StandardError,
			result.TimedOut,
			truncated);
	}

	Task DrainAsync(TimeSpan budget);
}

internal sealed class AdbProcessRunner : IAdbProcessRunner, IDisposable
{
	private readonly ConcurrentDictionary<int, Process> _liveProcesses = new();
	private readonly ILogger _logger;
	private readonly UserSessionEnd _sessionEnd;
	private readonly AdbServerShell _serverShell;
	private int _refusalLogged;
	private int _serverShellLogged;

	public AdbProcessRunner(ILogger logger, UserSessionEnd sessionEnd)
		: this(logger, sessionEnd, AdbServerShell.ResolvePort(Environment.GetEnvironmentVariable))
	{
	}

	internal AdbProcessRunner(ILogger logger, UserSessionEnd sessionEnd, int adbServerPort)
	{
		_logger = logger.ForContext<AdbProcessRunner>();
		_sessionEnd = sessionEnd;
		_serverShell = new AdbServerShell(adbServerPort);
	}

	public async Task<AdbProcessResult> RunAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		CancellationToken cancellationToken)
	{
		if (RunsThroughServer(arguments))
		{
			var viaServer = await RunThroughServerAsync(arguments, timeout, int.MaxValue, cancellationToken);
			return new AdbProcessResult(viaServer.Started,
				viaServer.ExitCode,
				viaServer.StandardOutput,
				viaServer.StandardError,
				viaServer.TimedOut);
		}

		Process process;
		try
		{
			process = StartProcess(executablePath, arguments);
		}
		catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
		{
			_logger.Debug(ex, "Failed to start {Executable}", executablePath);
			return new AdbProcessResult(false, -1, string.Empty, string.Empty, false);
		}

		_liveProcesses[process.Id] = process;
		try
		{
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			cts.CancelAfter(timeout);

			using var standardOutput = process.StandardOutput;
			using var standardError = process.StandardError;
			var outputTask = standardOutput.ReadToEndAsync(cts.Token);
			var errorTask = standardError.ReadToEndAsync(cts.Token);

			try
			{
				await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync(cts.Token));
				return new AdbProcessResult(true, process.ExitCode, outputTask.Result, errorTask.Result, false);
			}
			catch (OperationCanceledException)
			{
				KillQuietly(process);
				return new AdbProcessResult(true, -1, string.Empty, string.Empty, true);
			}
		}
		finally
		{
			_liveProcesses.TryRemove(process.Id, out _);
			process.Dispose();
		}
	}

	public async Task<AdbBoundedResult> RunBoundedAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		int maxChars,
		CancellationToken cancellationToken)
	{
		if (RunsThroughServer(arguments))
		{
			return await RunThroughServerAsync(arguments, timeout, maxChars, cancellationToken);
		}

		Process process;
		try
		{
			process = StartProcess(executablePath, arguments, true);
		}
		catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
		{
			_logger.Debug(ex, "Failed to start {Executable}", executablePath);
			return new AdbBoundedResult(false, -1, string.Empty, string.Empty, false, false);
		}

		_liveProcesses[process.Id] = process;
		try
		{
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			cts.CancelAfter(timeout);

			using var standardOutput = process.StandardOutput;
			using var standardError = process.StandardError;
			var outputTask = ReadBoundedAsync(standardOutput, maxChars, cts.Token);
			var errorTask = ReadBoundedAsync(standardError, maxChars, cts.Token);

			try
			{
				await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync(cts.Token));
				var (output, outputTruncated) = outputTask.Result;
				var (error, errorTruncated) = errorTask.Result;
				return new AdbBoundedResult(true,
					process.ExitCode,
					output,
					error,
					false,
					outputTruncated || errorTruncated);
			}
			catch (OperationCanceledException)
			{
				KillQuietly(process);
				return new AdbBoundedResult(true, -1, string.Empty, string.Empty, true, false);
			}
		}
		finally
		{
			_liveProcesses.TryRemove(process.Id, out _);
			process.Dispose();
		}
	}

	public async Task<AdbBinaryResult> RunBinaryAsync(
		string executablePath,
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		CancellationToken cancellationToken)
	{
		Process process;
		try
		{
			process = StartProcess(executablePath, arguments);
		}
		catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
		{
			_logger.Debug(ex, "Failed to start {Executable}", executablePath);
			return new AdbBinaryResult(false, -1, [], string.Empty, false);
		}

		_liveProcesses[process.Id] = process;
		try
		{
			using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			cts.CancelAfter(timeout);

			using var standardOutput = process.StandardOutput;
			using var standardError = process.StandardError;

			// A StreamReader would decode the PNG bytes as text and corrupt them on re-encoding, so the
			// raw stream is copied byte-for-byte instead.
			var outputStream = new MemoryStream();
			var copyTask = standardOutput.BaseStream.CopyToAsync(outputStream, cts.Token);
			var errorTask = standardError.ReadToEndAsync(cts.Token);

			try
			{
				await Task.WhenAll(copyTask, errorTask, process.WaitForExitAsync(cts.Token));
				return new AdbBinaryResult(true, process.ExitCode, outputStream.ToArray(), errorTask.Result, false);
			}
			catch (OperationCanceledException)
			{
				KillQuietly(process);
				return new AdbBinaryResult(true, -1, [], string.Empty, true);
			}
		}
		finally
		{
			_liveProcesses.TryRemove(process.Id, out _);
			process.Dispose();
		}
	}

	public async Task DrainAsync(TimeSpan budget)
	{
		var processes = _liveProcesses.Values.ToList();
		if (processes.Count == 0)
		{
			return;
		}

		try
		{
			using var cts = new CancellationTokenSource(budget);
			await Task.WhenAll(processes.Select(process => WaitQuietlyAsync(process, cts.Token)));
		}
		catch
		{
		}

		foreach (var process in processes)
		{
			KillQuietly(process);
		}
	}

	public void Dispose()
	{
		foreach (var process in _liveProcesses.Values)
		{
			try
			{
				process.Dispose();
			}
			catch (InvalidOperationException)
			{
			}
		}

		_liveProcesses.Clear();
	}

	private bool RunsThroughServer(IReadOnlyList<string> arguments)
	{
		return _sessionEnd.IsEnding && AdbServerShell.Handles(arguments);
	}

	private async Task<AdbBoundedResult> RunThroughServerAsync(
		IReadOnlyList<string> arguments,
		TimeSpan timeout,
		int maxChars,
		CancellationToken cancellationToken)
	{
		if (Interlocked.Exchange(ref _serverShellLogged, 1) == 0)
		{
			_logger.Information("Sending adb commands to the running adb server while the user session is ending");
		}

		using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		cts.CancelAfter(timeout);
		try
		{
			var result = await _serverShell.RunAsync(arguments, maxChars, cts.Token);
			if (result is null)
			{
				_logger.Debug("The adb server did not take the command");
				return new AdbBoundedResult(false, -1, string.Empty, string.Empty, false, false);
			}

			return new AdbBoundedResult(true,
				result.ExitCode,
				result.StandardOutput,
				result.StandardError,
				false,
				result.Truncated);
		}
		catch (OperationCanceledException)
		{
			return new AdbBoundedResult(true, -1, string.Empty, string.Empty, true, false);
		}
	}

	private Process StartProcess(
		string executablePath,
		IReadOnlyList<string> arguments,
		bool closeStandardInput = false)
	{
		// Windows fails DLL init (0xc0000142) for a process started while the session ends and shows
		// an error dialog for it, so nothing new is spawned once the session is ending.
		if (_sessionEnd.IsEnding)
		{
			if (Interlocked.Exchange(ref _refusalLogged, 1) == 0)
			{
				_logger.Information("Refusing to start adb while the user session is ending");
			}

			throw new InvalidOperationException("The user session is ending.");
		}

		var startInfo = new ProcessStartInfo(executablePath)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			RedirectStandardInput = closeStandardInput
		};

		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		AppImageEnvironment.RestoreOutside(startInfo);
		var process = Process.Start(startInfo)
			?? throw new InvalidOperationException($"Failed to start '{executablePath}'.");
		if (closeStandardInput)
		{
			process.StandardInput.Close();
		}

		return process;
	}

	// Keeps draining past the limit so a chatty process never blocks on a full pipe.
	private static async Task<(string Text, bool Truncated)> ReadBoundedAsync(
		StreamReader reader,
		int maxChars,
		CancellationToken cancellationToken)
	{
		var builder = new StringBuilder();
		var buffer = new char[8192];
		var truncated = false;
		int read;
		while ((read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
		{
			var room = maxChars - builder.Length;
			if (room > 0)
			{
				builder.Append(buffer, 0, Math.Min(read, room));
			}

			truncated |= read > room;
		}

		return (builder.ToString(), truncated);
	}

	private static async Task WaitQuietlyAsync(Process process, CancellationToken cancellationToken)
	{
		try
		{
			await process.WaitForExitAsync(cancellationToken);
		}
		catch (Exception ex) when (ex is OperationCanceledException
			or InvalidOperationException
			or ObjectDisposedException)
		{
		}
	}

	private void KillQuietly(Process process)
	{
		try
		{
			if (!process.HasExited)
			{
				process.Kill(true);
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ObjectDisposedException)
		{
			_logger.Debug(ex, "Failed to kill adb process {ProcessId}", process.Id);
		}
	}
}
