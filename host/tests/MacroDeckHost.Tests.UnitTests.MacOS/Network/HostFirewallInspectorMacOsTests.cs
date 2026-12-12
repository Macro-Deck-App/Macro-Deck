using System.Runtime.Versioning;
using MacroDeckHost.Infrastructure.Network.Firewall;

namespace MacroDeckHost.Tests.UnitTests.MacOS.Network;

[Platform("MacOsX")]
[SupportedOSPlatform("macos")]
public class HostFirewallInspectorMacOsTests
{
	[Test]
	public async Task The_application_firewall_state_is_read_without_administrator_rights()
	{
		var facts = await new HostFirewallInspector().Inspect(Environment.ProcessPath!, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(facts.Unreadable, Is.False);
			Assert.That(facts.MacOs, Is.Not.Null);
		});
	}
}
