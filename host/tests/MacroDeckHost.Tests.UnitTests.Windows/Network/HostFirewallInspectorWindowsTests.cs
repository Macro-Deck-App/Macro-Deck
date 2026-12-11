using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using MacroDeckHost.Infrastructure.Network.Firewall;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Tests.UnitTests.Windows.Network;

[Platform("Win")]
[SupportedOSPlatform("windows")]
public class HostFirewallInspectorWindowsTests
{
	[Test]
	public async Task The_firewall_policy_rules_and_network_categories_are_read_without_administrator_rights()
	{
		var service = await ProcessRunner.RunWithResultAsync("sc.exe", ["query", "MpsSvc"]);
		if (!service.StandardOutput.Contains("RUNNING", StringComparison.Ordinal))
		{
			Assert.Ignore("The Windows Firewall service (MpsSvc) is not running on this machine.");
		}

		var facts = await new HostFirewallInspector().Inspect(Environment.ProcessPath!, CancellationToken.None);
		var connected = NetworkInterface.GetAllNetworkInterfaces()
			.Any(nic => nic.OperationalStatus == OperationalStatus.Up
				&& nic.NetworkInterfaceType != NetworkInterfaceType.Loopback);

		Assert.Multiple(() =>
		{
			Assert.That(facts.Unreadable, Is.False);
			Assert.That(facts.Windows, Is.Not.Null);
			Assert.That(facts.Windows!.Rules, Is.Not.Empty, "Windows always carries built-in inbound rules");
			if (connected)
			{
				Assert.That(facts.Windows.AdapterProfiles, Is.Not.Empty);
			}
		});
	}
}
