using MacroDeckHost.Application.Network.Diagnostics;
using MacroDeckHost.Infrastructure.Network.Firewall;

namespace MacroDeckHost.Tests.UnitTests.Network.Diagnostics;

[TestFixture]
internal sealed class FirewallReaderParsingTests
{
	private const string Program = "/Applications/Macro Deck.app/Contents/MacOS/MacroDeckHost";

	private const string ListApps = """
									ALF: total number of apps = 2

									1 : /usr/libexec/remoted
									             (Allow incoming connections)

									2 : /Applications/Macro Deck.app
									             (Block incoming connections)
									""";

	[TestCase("Firewall is disabled. (State = 0)", 0)]
	[TestCase("Firewall is enabled. (State = 1)", 1)]
	[TestCase("Firewall is blocking all non-essential incoming connections. (State = 2)", 2)]
	public void The_global_state_is_read_from_its_state_number(string output, int expected)
	{
		Assert.That(MacOsFirewallReader.ParseGlobalState(output), Is.EqualTo(expected));
	}

	[TestCase("Firewall is enabled. (State = 1)", "Firewall has block all state set to enabled.", true)]
	[TestCase("Firewall is enabled. (State = 1)", "Firewall has block all state set to disabled.", false)]
	[TestCase("Firewall is blocking all non-essential incoming connections. (State = 2)", "", true)]
	public void Block_all_is_read_from_either_output(string global, string blockAll, bool expected)
	{
		Assert.That(MacOsFirewallReader.ParseBlockAll(global, blockAll), Is.EqualTo(expected));
	}

	[TestCase("""
			  Automatically allow built-in signed software ENABLED.
			  Automatically allow downloaded signed software ENABLED.
			  """,
		true)]
	[TestCase("""
			  Automatically allow built-in signed software ENABLED.
			  Automatically allow downloaded signed software DISABLED.
			  """,
		false)]
	public void Auto_allow_follows_the_downloaded_signed_software_line(string output, bool expected)
	{
		Assert.That(MacOsFirewallReader.ParseAllowDownloadedSigned(output), Is.EqualTo(expected));
	}

	[Test]
	public void The_host_is_found_through_its_app_bundle()
	{
		Assert.That(MacOsFirewallReader.ParseHostEntry(ListApps, MacOsFirewallReader.Candidates(Program)),
			Is.EqualTo(MacOsAppFirewallEntry.Blocked));
	}

	[Test]
	public void A_host_that_is_not_listed_is_reported_as_not_listed()
	{
		Assert.That(MacOsFirewallReader.ParseHostEntry(ListApps, ["/opt/other/MacroDeckHost"]),
			Is.EqualTo(MacOsAppFirewallEntry.NotListed));
	}

	[Test]
	public void Only_a_developer_id_authority_counts_as_signed()
	{
		const string developerId = """
								   Executable=/Applications/Macro Deck.app/Contents/MacOS/Macro Deck
								   Authority=Developer ID Application: Example GmbH (ABCDE12345)
								   Authority=Developer ID Certification Authority
								   """;
		const string adHoc = """
							 Executable=/tmp/MacroDeckHost
							 Signature=adhoc
							 """;

		Assert.Multiple(() =>
		{
			Assert.That(MacOsFirewallReader.ParseDeveloperIdAuthority(developerId), Is.True);
			Assert.That(MacOsFirewallReader.ParseDeveloperIdAuthority(adHoc), Is.False);
		});
	}

	[TestCase("ENABLED=yes", true)]
	[TestCase("# ENABLED=yes\nENABLED=no", false)]
	[TestCase("IPV6=yes\nENABLED=\"yes\"", true)]
	public void Ufw_is_active_when_its_config_enables_it(string config, bool expected)
	{
		Assert.That(LinuxFirewallReader.ParseUfwEnabled(config), Is.EqualTo(expected));
	}

	[Test]
	public void The_fix_command_matches_the_installer_command()
	{
		var command = WindowsFirewallCommand.Build(@"C:\Program Files\Macro Deck\host\MacroDeckHost.exe",
			"Macro Deck",
			@"C:\Windows\system32");

		Assert.That(command,
			Is.EqualTo("/D /S /C \"\"C:\\Windows\\system32\\netsh.exe\" advfirewall firewall delete rule"
				+ " name=all dir=in program=\"C:\\Program Files\\Macro Deck\\host\\MacroDeckHost.exe\""
				+ " & \"C:\\Windows\\system32\\netsh.exe\" advfirewall firewall add rule name=\"Macro Deck\" dir=in"
				+ " action=allow program=\"C:\\Program Files\\Macro Deck\\host\\MacroDeckHost.exe\" enable=yes"
				+ " profile=any protocol=TCP\""));
	}

	[TestCase(@"C:\Users\%USERNAME%\host\MacroDeckHost.exe")]
	[TestCase("C:\\Users\\a\" & calc & \"\\MacroDeckHost.exe")]
	[TestCase(@"host\MacroDeckHost.exe")]
	[TestCase(@"\\nas\tools\Macro Deck\host\MacroDeckHost.exe")]
	public void The_fix_command_refuses_a_path_cmd_would_reinterpret(string programPath)
	{
		Assert.That(WindowsFirewallCommand.Build(programPath, "Macro Deck", @"C:\Windows\system32"), Is.Null);
	}
}
