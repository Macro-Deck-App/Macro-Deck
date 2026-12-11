using System.ComponentModel;
using System.Diagnostics;
using MacroDeckHost.Application.Network.Diagnostics;
using Serilog;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

internal sealed class WindowsFirewallRuleInstaller : IHostFirewallRuleInstaller
{
	private const int ErrorCancelled = 1223;

	private readonly ILogger _logger = Log.ForContext<WindowsFirewallRuleInstaller>();

	public bool CanInstall(string programPath)
	{
		return OperatingSystem.IsWindows()
			&& WindowsFirewallCommand.IsUsableProgramPath(programPath)
			&& File.Exists(programPath);
	}

	public async Task<FirewallFixOutcome> Install(
		string programPath,
		string ruleName,
		CancellationToken cancellationToken)
	{
		var arguments = WindowsFirewallCommand.Build(programPath, ruleName, Environment.SystemDirectory);
		if (!OperatingSystem.IsWindows() || arguments is null || !File.Exists(programPath))
		{
			return FirewallFixOutcome.NotAvailable;
		}

		var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), arguments)
		{
			UseShellExecute = true,
			Verb = "runas",
			WindowStyle = ProcessWindowStyle.Hidden
		};

		try
		{
			using var process = Process.Start(startInfo);
			if (process is null)
			{
				return FirewallFixOutcome.Failed;
			}

			await process.WaitForExitAsync(cancellationToken);
			if (process.ExitCode != 0)
			{
				_logger.Warning("The elevated firewall rule command exited with {ExitCode}", process.ExitCode);
				return FirewallFixOutcome.Failed;
			}

			return FirewallFixOutcome.Fixed;
		}
		catch (Win32Exception e) when (e.NativeErrorCode == ErrorCancelled)
		{
			return FirewallFixOutcome.Declined;
		}
		catch (Win32Exception e)
		{
			_logger.Warning(e, "Could not start the elevated firewall rule command");
			return FirewallFixOutcome.Failed;
		}
	}
}

internal static class WindowsFirewallCommand
{
	private static readonly char[] _unsafeCharacters = ['"', '%', '\r', '\n'];

	public static bool IsUsableProgramPath(string programPath)
	{
		return IsDriveAbsolute(programPath) && programPath.IndexOfAny(_unsafeCharacters) < 0;
	}

	public static string? Build(string programPath, string ruleName, string systemDirectory)
	{
		// A quote or line break ends the quoted path early and cmd.exe expands %VAR% even inside quotes,
		// so any of them would let other text into a command that runs elevated.
		if (!IsUsableProgramPath(programPath) || ruleName.Length == 0 || ruleName.IndexOfAny(_unsafeCharacters) >= 0)
		{
			return null;
		}

		var netsh = systemDirectory.TrimEnd('\\') + "\\netsh.exe";
		return $"/D /S /C \"\"{netsh}\" advfirewall firewall delete rule name=all dir=in program=\"{programPath}\""
			+ $" & \"{netsh}\" advfirewall firewall add rule name=\"{ruleName}\" dir=in action=allow"
			+ $" program=\"{programPath}\" enable=yes profile=any protocol=TCP\"";
	}

	private static bool IsDriveAbsolute(string path)
	{
		return path.Length > 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\';
	}
}

internal sealed class UnsupportedFirewallRuleInstaller : IHostFirewallRuleInstaller
{
	public bool CanInstall(string programPath)
	{
		return false;
	}

	public Task<FirewallFixOutcome> Install(string programPath, string ruleName, CancellationToken cancellationToken)
	{
		return Task.FromResult(FirewallFixOutcome.NotAvailable);
	}
}
