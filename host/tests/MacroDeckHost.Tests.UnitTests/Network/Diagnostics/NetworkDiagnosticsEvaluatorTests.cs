using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Network.Diagnostics;
using static MacroDeckHost.Tests.UnitTests.Network.ConnectAddressesTests;

namespace MacroDeckHost.Tests.UnitTests.Network.Diagnostics;

[TestFixture]
internal sealed class NetworkDiagnosticsEvaluatorTests
{
	private const string Host = @"C:\Users\deck\AppData\Local\Macro Deck\host\MacroDeckHost.exe";
	private const string WifiId = "{6F1F9C1A-1111-4E3D-9A55-3B0C8A1E0001}";
	private const string WslId = "{6F1F9C1A-2222-4E3D-9A55-3B0C8A1E0002}";

	private static readonly LocalInterfaceAddress _wifi = Address("192.168.20.13", NetworkAdapterKind.Lan, WifiId);
	private static readonly LocalInterfaceAddress _wsl = Address("172.27.48.1", NetworkAdapterKind.Virtual, WslId);
	private static readonly LocalInterfaceAddress _tailscale = Address("100.123.95.52", NetworkAdapterKind.Vpn);

	[Test]
	public void A_listener_that_did_not_open_fails_and_points_at_the_port_section()
	{
		var check = Find(Evaluate(listenerAvailable: false), NetworkDiagnosticChecks.Listener);

		Assert.Multiple(() =>
		{
			Assert.That(check.Status, Is.EqualTo(NetworkDiagnosticStatus.Fail));
			Assert.That(check.DocsAnchor, Is.EqualTo(NetworkDiagnosticAnchors.NotListening));
			Assert.That(check.Parameters["port"], Is.EqualTo("8193"));
		});
	}

	[Test]
	public void A_listener_with_http_and_https_reports_both_ports()
	{
		var check = Find(Evaluate(PublicEndpointSet.HttpAndHttps(8193, 8194)),
			NetworkDiagnosticChecks.Listener);

		Assert.Multiple(() =>
		{
			Assert.That(check.Status, Is.EqualTo(NetworkDiagnosticStatus.Pass));
			Assert.That(check.Outcome, Is.EqualTo("HttpAndHttps"));
			Assert.That(check.Parameters["httpsPort"], Is.EqualTo("8194"));
		});
	}

	[Test]
	public void A_lan_address_next_to_a_vpn_passes_and_only_marks_the_vpn_row()
	{
		var report = Evaluate(addresses: [_wifi, _tailscale]);

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Addresses).Status,
				Is.EqualTo(NetworkDiagnosticStatus.Pass));
			Assert.That(report.Addresses.Single(row => row.Address == _tailscale).OfferedToDevices, Is.False);
			Assert.That(report.Addresses.Single(row => row.Address == _wifi).OfferedToDevices, Is.True);
		});
	}

	[Test]
	public void Only_unusual_addresses_warn_and_are_still_offered()
	{
		var report = Evaluate(addresses: [_tailscale]);

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Addresses).Status,
				Is.EqualTo(NetworkDiagnosticStatus.Warning));
			Assert.That(report.Addresses.Single().OfferedToDevices, Is.True);
		});
	}

	[Test]
	public void Only_self_assigned_addresses_blame_the_missing_router_address_not_a_virtual_adapter()
	{
		var check = Find(Evaluate(addresses: [Address("169.254.10.20", NetworkAdapterKind.LinkLocal)]),
			NetworkDiagnosticChecks.Addresses);

		Assert.Multiple(() =>
		{
			Assert.That(check.Status, Is.EqualTo(NetworkDiagnosticStatus.Warning));
			Assert.That(check.Outcome, Is.EqualTo("OnlySelfAssigned"));
		});
	}

	[Test]
	public void No_address_at_all_fails()
	{
		Assert.That(Find(Evaluate(addresses: []), NetworkDiagnosticChecks.Addresses).Status,
			Is.EqualTo(NetworkDiagnosticStatus.Fail));
	}

	[Test]
	public void An_allow_rule_for_every_profile_of_the_connect_interfaces_passes()
	{
		var report = EvaluateWindows(Windows([Rule(true, WindowsFirewallProfiles.All)]));

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Status, Is.EqualTo(NetworkDiagnosticStatus.Pass));
			Assert.That(report.FirewallFixAvailable, Is.False);
		});
	}

	[Test]
	public void A_private_only_rule_passes_when_only_an_excluded_adapter_is_on_a_public_network()
	{
		var facts = Windows([Rule(true, WindowsFirewallProfiles.Private)],
			new Dictionary<Guid, WindowsFirewallProfiles>
			{
				[Guid.Parse(WifiId)] = WindowsFirewallProfiles.Private,
				[Guid.Parse(WslId)] = WindowsFirewallProfiles.Public
			});

		var report = EvaluateWindows(facts, [_wifi, _wsl]);

		Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Status, Is.EqualTo(NetworkDiagnosticStatus.Pass));
	}

	[Test]
	public void A_private_only_rule_fails_while_the_lan_is_public_and_offers_the_fix()
	{
		var facts = Windows([Rule(true, WindowsFirewallProfiles.Private)],
			new Dictionary<Guid, WindowsFirewallProfiles>
			{
				[Guid.Parse(WifiId)] = WindowsFirewallProfiles.Public
			});

		var report = EvaluateWindows(facts);
		var check = Find(report, NetworkDiagnosticChecks.Rule);

		Assert.Multiple(() =>
		{
			Assert.That(check.Status, Is.EqualTo(NetworkDiagnosticStatus.Fail));
			Assert.That(check.Outcome, Is.EqualTo("WindowsMissing"));
			Assert.That(report.FirewallFixAvailable, Is.True);
		});
	}

	[Test]
	public void A_network_that_allows_incoming_connections_by_default_needs_no_rule()
	{
		var report = EvaluateWindows(Windows() with { DefaultInboundAllowProfiles = WindowsFirewallProfiles.Private });

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Status, Is.EqualTo(NetworkDiagnosticStatus.Pass));
			Assert.That(report.FirewallFixAvailable, Is.False);
		});
	}

	[Test]
	public void A_block_rule_still_wins_on_a_network_that_allows_by_default()
	{
		var report = EvaluateWindows(Windows([Rule(false, WindowsFirewallProfiles.Private)]) with
		{
			DefaultInboundAllowProfiles = WindowsFirewallProfiles.Private
		});

		Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Outcome, Is.EqualTo("WindowsBlocked"));
	}

	[Test]
	public void A_rule_that_covers_only_some_connect_profiles_names_the_missing_ones()
	{
		var facts = Windows([Rule(true, WindowsFirewallProfiles.Private)],
			new Dictionary<Guid, WindowsFirewallProfiles>
			{
				[Guid.Parse(WifiId)] = WindowsFirewallProfiles.Private,
				[Guid.Parse(WslId)] = WindowsFirewallProfiles.Public
			});

		var lanOnWsl = _wsl with { Kind = NetworkAdapterKind.Lan };
		var check = Find(EvaluateWindows(facts, [_wifi, lanOnWsl]), NetworkDiagnosticChecks.Rule);

		Assert.Multiple(() =>
		{
			Assert.That(check.Outcome, Is.EqualTo("WindowsProfileGap"));
			Assert.That(check.Parameters["profiles"], Is.EqualTo("public"));
		});
	}

	[Test]
	public void A_block_rule_wins_over_an_allow_rule()
	{
		var report = EvaluateWindows(Windows([
			Rule(true, WindowsFirewallProfiles.All),
			Rule(false, WindowsFirewallProfiles.Private)
		]));

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Outcome, Is.EqualTo("WindowsBlocked"));
			Assert.That(report.FirewallFixAvailable, Is.True);
		});
	}

	[Test]
	public void A_udp_block_rule_or_one_for_another_profile_does_not_block()
	{
		var report = EvaluateWindows(Windows([
			Rule(true, WindowsFirewallProfiles.All),
			Rule(false, WindowsFirewallProfiles.Private, WindowsFirewallProtocol.Other),
			Rule(false, WindowsFirewallProfiles.Public)
		]));

		Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Status, Is.EqualTo(NetworkDiagnosticStatus.Pass));
	}

	[Test]
	public void A_disabled_rule_or_one_for_another_program_does_not_count()
	{
		var report = EvaluateWindows(Windows([
			Rule(true, WindowsFirewallProfiles.All) with { Enabled = false },
			Rule(true, WindowsFirewallProfiles.All) with { ApplicationName = @"C:\Tools\other.exe" }
		]));

		Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Outcome, Is.EqualTo("WindowsMissing"));
	}

	[Test]
	public void The_program_path_matches_regardless_of_case_and_environment_variables()
	{
		Environment.SetEnvironmentVariable("MACRODECK_TEST_LOCALAPPDATA", @"C:\Users\deck\AppData\Local");
		try
		{
			var rule = Rule(true, WindowsFirewallProfiles.All) with
			{
				ApplicationName = @"%MACRODECK_TEST_LOCALAPPDATA%\MACRO DECK\host\macrodeckhost.exe"
			};

			Assert.That(Find(EvaluateWindows(Windows([rule])), NetworkDiagnosticChecks.Rule).Status,
				Is.EqualTo(NetworkDiagnosticStatus.Pass));
		}
		finally
		{
			Environment.SetEnvironmentVariable("MACRODECK_TEST_LOCALAPPDATA", null);
		}
	}

	[Test]
	public void A_port_rule_counts_only_when_it_covers_every_public_port()
	{
		var httpOnly = Rule(true, WindowsFirewallProfiles.All) with
		{
			ApplicationName = null,
			LocalPorts = "8193"
		};
		var both = httpOnly with { LocalPorts = "8000-8193,8194" };
		var endpoints = PublicEndpointSet.HttpAndHttps(8193, 8194);

		Assert.Multiple(() =>
		{
			Assert.That(Find(EvaluateWindows(Windows([httpOnly]), endpoints: endpoints),
						NetworkDiagnosticChecks.Rule)
					.Outcome,
				Is.EqualTo("WindowsMissing"));
			Assert.That(Find(EvaluateWindows(Windows([both]), endpoints: endpoints),
						NetworkDiagnosticChecks.Rule)
					.Outcome,
				Is.EqualTo("WindowsAllowed"));
		});
	}

	[Test]
	public void Blocking_all_incoming_connections_fails_and_offers_no_fix()
	{
		var report = EvaluateWindows(Windows(blockAll: WindowsFirewallProfiles.Private));

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Firewall).Outcome, Is.EqualTo("WindowsBlockAll"));
			Assert.That(report.Checks.Any(check => check.Id == NetworkDiagnosticChecks.Rule), Is.False);
			Assert.That(report.FirewallFixAvailable, Is.False);
		});
	}

	[Test]
	public void Rules_managed_by_group_policy_warn_and_offer_no_fix()
	{
		var report = EvaluateWindows(Windows() with { LocalRulesIgnoredByPolicy = true });

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Firewall).Outcome, Is.EqualTo("WindowsPolicy"));
			Assert.That(report.FirewallFixAvailable, Is.False);
		});
	}

	[Test]
	public void Another_firewall_product_is_reported_when_windows_firewall_is_off_but_security_center_is_healthy()
	{
		var report = EvaluateWindows(Windows(enabled: WindowsFirewallProfiles.None, securityCenterHealthy: true));

		Assert.Multiple(() =>
		{
			Assert.That(Find(report, NetworkDiagnosticChecks.Firewall).Outcome, Is.EqualTo("WindowsOtherProduct"));
			Assert.That(Find(report, NetworkDiagnosticChecks.Firewall).Status,
				Is.EqualTo(NetworkDiagnosticStatus.Warning));
			Assert.That(report.FirewallFixAvailable, Is.False);
		});
	}

	[Test]
	public void No_fix_is_offered_where_the_installer_is_not_supported()
	{
		var report = NetworkDiagnosticsEvaluator.Evaluate(PublicEndpointSet.HttpOnly(8193),
			true,
			[_wifi],
			new HostFirewallFacts { Windows = Windows() },
			Host,
			false);

		Assert.That(report.FirewallFixAvailable, Is.False);
	}

	[Test]
	public void The_profile_of_each_address_is_reported()
	{
		var report = EvaluateWindows(Windows(), [_wifi, _wsl]);

		Assert.Multiple(() =>
		{
			Assert.That(report.Addresses.Single(row => row.Address == _wifi).Profile,
				Is.EqualTo(WindowsFirewallProfiles.Private));
			Assert.That(report.Addresses.Single(row => row.Address == _wsl).Profile, Is.Null);
		});
	}

	[TestCase(false,
		false,
		MacOsAppFirewallEntry.NotListed,
		false,
		"firewall",
		"MacOsOff",
		NetworkDiagnosticStatus.Pass)]
	[TestCase(true,
		true,
		MacOsAppFirewallEntry.Allowed,
		false,
		"firewall",
		"MacOsBlockAll",
		NetworkDiagnosticStatus.Fail)]
	[TestCase(true, false, MacOsAppFirewallEntry.Blocked, false, "rule", "MacOsBlocked", NetworkDiagnosticStatus.Fail)]
	[TestCase(true, false, MacOsAppFirewallEntry.Allowed, false, "rule", "MacOsAllowed", NetworkDiagnosticStatus.Pass)]
	[TestCase(true,
		false,
		MacOsAppFirewallEntry.NotListed,
		true,
		"rule",
		"MacOsAllowedSigned",
		NetworkDiagnosticStatus.Pass)]
	[TestCase(true,
		false,
		MacOsAppFirewallEntry.NotListed,
		false,
		"rule",
		"MacOsNotListed",
		NetworkDiagnosticStatus.Warning)]
	public void The_macos_application_firewall_is_judged_by_its_state_and_the_host_entry(
		bool enabled,
		bool blockAll,
		MacOsAppFirewallEntry entry,
		bool developerIdSigned,
		string checkId,
		string outcome,
		NetworkDiagnosticStatus status)
	{
		var report = Evaluate(firewall: new HostFirewallFacts
		{
			MacOs = new MacOsFirewallFacts(enabled, blockAll, true, entry, developerIdSigned)
		});
		var check = Find(report, checkId);

		Assert.Multiple(() =>
		{
			Assert.That(check.Outcome, Is.EqualTo(outcome));
			Assert.That(check.Status, Is.EqualTo(status));
			Assert.That(check.DocsAnchor, Is.EqualTo(NetworkDiagnosticAnchors.MacOsFirewall));
		});
	}

	[Test]
	public void An_unsigned_host_is_not_treated_as_auto_allowed_even_with_auto_allow_on()
	{
		var report = Evaluate(firewall: new HostFirewallFacts
		{
			MacOs = new MacOsFirewallFacts(true, false, true, MacOsAppFirewallEntry.NotListed, false)
		});

		Assert.That(Find(report, NetworkDiagnosticChecks.Rule).Status, Is.EqualTo(NetworkDiagnosticStatus.Warning));
	}

	[TestCase(true, false, "LinuxUfw", NetworkDiagnosticStatus.Warning)]
	[TestCase(false, true, "LinuxFirewalld", NetworkDiagnosticStatus.Warning)]
	[TestCase(true, true, "LinuxUfwAndFirewalld", NetworkDiagnosticStatus.Warning)]
	[TestCase(false, false, "LinuxNone", NetworkDiagnosticStatus.Pass)]
	public void An_active_linux_firewall_is_a_hint(
		bool ufw,
		bool firewalld,
		string outcome,
		NetworkDiagnosticStatus status)
	{
		var check = Find(Evaluate(firewall: new HostFirewallFacts { Linux = new LinuxFirewallFacts(ufw, firewalld) }),
			NetworkDiagnosticChecks.Firewall);

		Assert.Multiple(() =>
		{
			Assert.That(check.Outcome, Is.EqualTo(outcome));
			Assert.That(check.Status, Is.EqualTo(status));
		});
	}

	[Test]
	public void A_firewall_that_could_not_be_read_warns_instead_of_passing()
	{
		var check = Find(Evaluate(firewall: HostFirewallFacts.CouldNotBeRead), NetworkDiagnosticChecks.Firewall);

		Assert.That(check.Status, Is.EqualTo(NetworkDiagnosticStatus.Warning));
	}

	private static NetworkDiagnosticsReport Evaluate(
		PublicEndpointSet? endpoints = null,
		bool listenerAvailable = true,
		IReadOnlyList<LocalInterfaceAddress>? addresses = null,
		HostFirewallFacts? firewall = null)
	{
		return NetworkDiagnosticsEvaluator.Evaluate(endpoints ?? PublicEndpointSet.HttpOnly(8193),
			listenerAvailable,
			addresses ?? [_wifi],
			firewall ?? HostFirewallFacts.NotSupported,
			Host,
			true);
	}

	private static NetworkDiagnosticsReport EvaluateWindows(
		WindowsFirewallFacts facts,
		IReadOnlyList<LocalInterfaceAddress>? addresses = null,
		PublicEndpointSet? endpoints = null)
	{
		return Evaluate(endpoints, true, addresses ?? [_wifi], new HostFirewallFacts { Windows = facts });
	}

	private static WindowsFirewallFacts Windows(
		IReadOnlyList<WindowsFirewallRuleFacts>? rules = null,
		IReadOnlyDictionary<Guid, WindowsFirewallProfiles>? adapters = null,
		WindowsFirewallProfiles enabled = WindowsFirewallProfiles.All,
		WindowsFirewallProfiles blockAll = WindowsFirewallProfiles.None,
		bool securityCenterHealthy = true)
	{
		return new WindowsFirewallFacts(WindowsFirewallProfiles.Private,
			enabled,
			blockAll,
			WindowsFirewallProfiles.None,
			false,
			securityCenterHealthy,
			rules ?? [],
			adapters
			?? new Dictionary<Guid, WindowsFirewallProfiles>
			{
				[Guid.Parse(WifiId)] = WindowsFirewallProfiles.Private
			});
	}

	private static WindowsFirewallRuleFacts Rule(
		bool allow,
		WindowsFirewallProfiles profiles,
		WindowsFirewallProtocol protocol = WindowsFirewallProtocol.Tcp)
	{
		return new WindowsFirewallRuleFacts(true, true, allow, profiles, protocol, Host, null);
	}

	private static NetworkDiagnosticCheck Find(NetworkDiagnosticsReport report, string id)
	{
		return report.Checks.Single(check => check.Id == id);
	}
}
