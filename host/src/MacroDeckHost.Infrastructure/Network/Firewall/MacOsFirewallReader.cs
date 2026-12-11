using System.Globalization;
using System.Text.RegularExpressions;
using MacroDeckHost.Application.Network.Diagnostics;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

internal static partial class MacOsFirewallReader
{
	private const string SocketFilter = "/usr/libexec/ApplicationFirewall/socketfilterfw";
	private const string CodeSign = "/usr/bin/codesign";

	public static async Task<MacOsFirewallFacts> Read(string programPath, CancellationToken cancellationToken)
	{
		var global = await Run(SocketFilter, ["--getglobalstate"], cancellationToken);
		var blockAll = await Run(SocketFilter, ["--getblockall"], cancellationToken);
		var allowSigned = await Run(SocketFilter, ["--getallowsigned"], cancellationToken);
		var apps = await Run(SocketFilter, ["--listapps"], cancellationToken);
		var signingTarget = BundleOf(programPath) ?? programPath;

		return new MacOsFirewallFacts(ParseGlobalState(global.StandardOutput) > 0,
			ParseBlockAll(global.StandardOutput, blockAll.StandardOutput),
			ParseAllowDownloadedSigned(allowSigned.StandardOutput),
			ParseHostEntry(apps.StandardOutput, Candidates(programPath)),
			await IsDeveloperIdSigned(signingTarget, cancellationToken));
	}

	internal static int ParseGlobalState(string output)
	{
		var match = StatePattern().Match(output);
		if (match.Success)
		{
			return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
		}

		return output.Contains("enabled", StringComparison.OrdinalIgnoreCase)
			&& !output.Contains("disabled", StringComparison.OrdinalIgnoreCase)
				? 1
				: 0;
	}

	internal static bool ParseBlockAll(string globalState, string blockAll)
	{
		// State 2 is how older releases report "Block all incoming connections" in the global state.
		if (ParseGlobalState(globalState) == 2)
		{
			return true;
		}

		return blockAll.Contains("enabled", StringComparison.OrdinalIgnoreCase)
			&& !blockAll.Contains("disabled", StringComparison.OrdinalIgnoreCase);
	}

	internal static bool ParseAllowDownloadedSigned(string output)
	{
		return output.Split('\n')
			.Any(line => line.Contains("downloaded", StringComparison.OrdinalIgnoreCase)
				&& line.Contains("enabled", StringComparison.OrdinalIgnoreCase)
				&& !line.Contains("disabled", StringComparison.OrdinalIgnoreCase));
	}

	internal static MacOsAppFirewallEntry ParseHostEntry(string listApps, IReadOnlyList<string> candidates)
	{
		var lines = listApps.Split('\n').Select(line => line.Trim()).ToList();
		for (var index = 0; index < lines.Count; index++)
		{
			var entry = EntryPattern().Match(lines[index]);
			if (!entry.Success
				|| !candidates.Contains(entry.Groups[1].Value.Trim(), StringComparer.Ordinal))
			{
				continue;
			}

			var state = index + 1 < lines.Count ? lines[index + 1] : string.Empty;
			return state.Contains("Block", StringComparison.OrdinalIgnoreCase)
				? MacOsAppFirewallEntry.Blocked
				: MacOsAppFirewallEntry.Allowed;
		}

		return MacOsAppFirewallEntry.NotListed;
	}

	internal static bool ParseDeveloperIdAuthority(string codesignDetails)
	{
		return codesignDetails.Split('\n')
			.Any(line => line.Trim().StartsWith("Authority=Developer ID Application:", StringComparison.Ordinal));
	}

	internal static IReadOnlyList<string> Candidates(string programPath)
	{
		var candidates = new List<string> { programPath };
		if (BundleOf(programPath) is { } bundle)
		{
			candidates.Add(bundle);
		}

		return candidates;
	}

	private static string? BundleOf(string programPath)
	{
		for (var directory = Path.GetDirectoryName(programPath);
			!string.IsNullOrEmpty(directory);
			directory = Path.GetDirectoryName(directory))
		{
			if (directory.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
			{
				return directory;
			}
		}

		return null;
	}

	private static async Task<bool> IsDeveloperIdSigned(string path, CancellationToken cancellationToken)
	{
		var verify = await Run(CodeSign, ["--verify", "--strict", path], cancellationToken);
		if (!verify.Succeeded)
		{
			return false;
		}

		var details = await Run(CodeSign, ["-dv", "--verbose=2", path], cancellationToken);
		return ParseDeveloperIdAuthority(details.StandardError + details.StandardOutput);
	}

	private static Task<ProcessRunner.ProcessResult> Run(
		string fileName,
		IReadOnlyList<string> arguments,
		CancellationToken cancellationToken)
	{
		return ProcessRunner.RunWithResultAsync(fileName, arguments, cancellationToken);
	}

	[GeneratedRegex(@"\(State = (\d+)\)")]
	private static partial Regex StatePattern();

	[GeneratedRegex(@"^\d+\s*:\s*(.+)$")]
	private static partial Regex EntryPattern();
}
