using MacroDeckHost.Application.Network.Diagnostics;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

internal static class LinuxFirewallReader
{
	private const string UfwConfig = "/etc/ufw/ufw.conf";

	public static async Task<LinuxFirewallFacts> Read(CancellationToken cancellationToken)
	{
		var ufw = File.Exists(UfwConfig) && ParseUfwEnabled(await File.ReadAllTextAsync(UfwConfig, cancellationToken));

		var firewalld = false;
		if (ProcessRunner.CommandExists("firewall-cmd"))
		{
			var state = await ProcessRunner.RunWithResultAsync("firewall-cmd", ["--state"], cancellationToken);
			firewalld = state.Succeeded && state.StandardOutput.Trim() == "running";
		}

		return new LinuxFirewallFacts(ufw, firewalld);
	}

	internal static bool ParseUfwEnabled(string config)
	{
		return config.Split('\n')
			.Select(line => line.Trim())
			.Where(line => !line.StartsWith('#'))
			.Select(line => line.Split('=', 2))
			.Any(pair => pair.Length == 2
				&& pair[0].Trim() == "ENABLED"
				&& pair[1].Trim().Trim('"', '\'').Equals("yes", StringComparison.OrdinalIgnoreCase));
	}
}
