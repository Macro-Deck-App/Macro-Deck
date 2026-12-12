using System.Globalization;
using MacroDeckHost.Application.Configuration;

namespace MacroDeckHost.Application.Network.Diagnostics;

public static class NetworkDiagnosticsEvaluator
{
	public static NetworkDiagnosticsReport Evaluate(
		PublicEndpointSet endpoints,
		bool listenerAvailable,
		IReadOnlyList<LocalInterfaceAddress> addresses,
		HostFirewallFacts firewall,
		string programPath,
		bool firewallFixSupported)
	{
		var selection = ConnectAddresses.Select(addresses);
		var offered = selection.Addresses.Select(address => address.Address).ToHashSet();
		var checks = new List<NetworkDiagnosticCheck>
		{
			ListenerCheck(endpoints, listenerAvailable),
			AddressesCheck(selection, addresses)
		};

		var fixAvailable = false;
		if (firewall.Windows is { } windows)
		{
			var ports = endpoints.Endpoints.Select(endpoint => endpoint.Port).ToList();
			var rule = AddWindowsChecks(checks,
				windows,
				ConnectProfiles(windows, selection.Addresses),
				programPath,
				ports);
			fixAvailable = firewallFixSupported && rule is { Status: NetworkDiagnosticStatus.Fail };
		}
		else if (firewall.MacOs is { } macOs)
		{
			AddMacOsChecks(checks, macOs);
		}
		else if (firewall.Linux is { } linux)
		{
			checks.Add(LinuxCheck(linux));
		}
		else if (firewall.Unreadable)
		{
			checks.Add(Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Warning,
				"Unreadable",
				NetworkDiagnosticAnchors.DeviceCannotConnect));
		}

		var rows = addresses
			.Where(address => address.Kind != NetworkAdapterKind.Loopback)
			.Select(address => new NetworkDiagnosticAddress(address,
				offered.Contains(address.Address),
				firewall.Windows is { } facts ? ProfileOf(facts, address) : null))
			.ToList();

		return new NetworkDiagnosticsReport(checks, rows, fixAvailable);
	}

	public static string FormatProfiles(WindowsFirewallProfiles profiles)
	{
		var names = new List<string>();
		if (profiles.HasFlag(WindowsFirewallProfiles.Domain))
		{
			names.Add("domain");
		}

		if (profiles.HasFlag(WindowsFirewallProfiles.Private))
		{
			names.Add("private");
		}

		if (profiles.HasFlag(WindowsFirewallProfiles.Public))
		{
			names.Add("public");
		}

		return string.Join(',', names);
	}

	private static NetworkDiagnosticCheck ListenerCheck(PublicEndpointSet endpoints, bool listenerAvailable)
	{
		if (!listenerAvailable || !endpoints.HasPublicListener)
		{
			return Check(NetworkDiagnosticChecks.Listener,
				NetworkDiagnosticStatus.Fail,
				"NotListening",
				NetworkDiagnosticAnchors.NotListening,
				("port", Number(endpoints.PublicPort)));
		}

		return (endpoints.HttpPort, endpoints.HttpsPort) switch
		{
			({ } http, { } https) => Check(NetworkDiagnosticChecks.Listener,
				NetworkDiagnosticStatus.Pass,
				"HttpAndHttps",
				NetworkDiagnosticAnchors.Overview,
				("port", Number(http)),
				("httpsPort", Number(https))),
			(null, { } https) => Check(NetworkDiagnosticChecks.Listener,
				NetworkDiagnosticStatus.Pass,
				"Https",
				NetworkDiagnosticAnchors.Overview,
				("httpsPort", Number(https))),
			_ => Check(NetworkDiagnosticChecks.Listener,
				NetworkDiagnosticStatus.Pass,
				"Http",
				NetworkDiagnosticAnchors.Overview,
				("port", Number(endpoints.HttpPort ?? endpoints.PublicPort)))
		};
	}

	private static NetworkDiagnosticCheck AddressesCheck(
		ConnectAddressSelection selection,
		IReadOnlyList<LocalInterfaceAddress> addresses)
	{
		if (selection.Addresses.Count == 0)
		{
			return Check(NetworkDiagnosticChecks.Addresses,
				NetworkDiagnosticStatus.Fail,
				"None",
				NetworkDiagnosticAnchors.DeviceCannotConnect);
		}

		if (selection.UsedFallback)
		{
			return Check(NetworkDiagnosticChecks.Addresses,
				NetworkDiagnosticStatus.Warning,
				selection.Addresses.All(address => address.Kind == NetworkAdapterKind.LinkLocal)
					? "OnlySelfAssigned"
					: "NoLanAddress",
				NetworkDiagnosticAnchors.AddressesNotInQrCode);
		}

		var excluded = addresses.Count(address =>
			address.Kind is not (NetworkAdapterKind.Lan or NetworkAdapterKind.Loopback));
		return Check(NetworkDiagnosticChecks.Addresses,
			NetworkDiagnosticStatus.Pass,
			excluded > 0 ? "LanWithExcluded" : "Lan",
			excluded > 0 ? NetworkDiagnosticAnchors.AddressesNotInQrCode : NetworkDiagnosticAnchors.Overview,
			("count", Number(selection.Addresses.Count)),
			("excluded", Number(excluded)));
	}

	private static NetworkDiagnosticCheck? AddWindowsChecks(
		List<NetworkDiagnosticCheck> checks,
		WindowsFirewallFacts facts,
		WindowsFirewallProfiles connectProfiles,
		string programPath,
		IReadOnlyList<int> ports)
	{
		var active = connectProfiles & facts.EnabledProfiles;
		if (active == WindowsFirewallProfiles.None)
		{
			checks.Add(facts.SecurityCenterFirewallHealthy
				? Check(NetworkDiagnosticChecks.Firewall,
					NetworkDiagnosticStatus.Warning,
					"WindowsOtherProduct",
					NetworkDiagnosticAnchors.OtherFirewall)
				: Check(NetworkDiagnosticChecks.Firewall,
					NetworkDiagnosticStatus.Pass,
					"WindowsOff",
					NetworkDiagnosticAnchors.WindowsFirewall));
			return null;
		}

		var blockAll = facts.BlockAllInboundProfiles & active;
		if (blockAll != WindowsFirewallProfiles.None)
		{
			checks.Add(Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Fail,
				"WindowsBlockAll",
				NetworkDiagnosticAnchors.WindowsFirewall,
				("profiles", FormatProfiles(blockAll))));
			return null;
		}

		if (facts.LocalRulesIgnoredByPolicy)
		{
			checks.Add(Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Warning,
				"WindowsPolicy",
				NetworkDiagnosticAnchors.WindowsFirewall));
			return null;
		}

		checks.Add(Check(NetworkDiagnosticChecks.Firewall,
			NetworkDiagnosticStatus.Pass,
			"WindowsOn",
			NetworkDiagnosticAnchors.WindowsFirewall,
			("profiles", FormatProfiles(active))));

		var applicable = facts.Rules
			.Where(rule => rule.Enabled
				&& rule.Inbound
				&& rule.Protocol is WindowsFirewallProtocol.Tcp or WindowsFirewallProtocol.Any
				&& (rule.Profiles & active) != WindowsFirewallProfiles.None
				&& Covers(rule, programPath, ports))
			.ToList();

		var blocked = applicable.Where(rule => !rule.Allow)
				.Aggregate(WindowsFirewallProfiles.None, (profiles, rule) => profiles | rule.Profiles)
			& active;
		var allowed = applicable.Where(rule => rule.Allow)
				.Aggregate(facts.DefaultInboundAllowProfiles, (profiles, rule) => profiles | rule.Profiles)
			& active;

		var check = blocked != WindowsFirewallProfiles.None
			? Check(NetworkDiagnosticChecks.Rule,
				NetworkDiagnosticStatus.Fail,
				"WindowsBlocked",
				NetworkDiagnosticAnchors.WindowsFirewall,
				("profiles", FormatProfiles(blocked)))
			: allowed == active
				? Check(NetworkDiagnosticChecks.Rule,
					NetworkDiagnosticStatus.Pass,
					"WindowsAllowed",
					NetworkDiagnosticAnchors.WindowsFirewall,
					("profiles", FormatProfiles(allowed)))
				: allowed == WindowsFirewallProfiles.None
					? Check(NetworkDiagnosticChecks.Rule,
						NetworkDiagnosticStatus.Fail,
						"WindowsMissing",
						NetworkDiagnosticAnchors.WindowsFirewall)
					: Check(NetworkDiagnosticChecks.Rule,
						NetworkDiagnosticStatus.Fail,
						"WindowsProfileGap",
						NetworkDiagnosticAnchors.WindowsFirewall,
						("profiles", FormatProfiles(active & ~allowed)));
		checks.Add(check);
		return check;
	}

	private static void AddMacOsChecks(List<NetworkDiagnosticCheck> checks, MacOsFirewallFacts facts)
	{
		if (!facts.Enabled)
		{
			checks.Add(Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Pass,
				"MacOsOff",
				NetworkDiagnosticAnchors.MacOsFirewall));
			return;
		}

		if (facts.BlockAllIncoming)
		{
			checks.Add(Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Fail,
				"MacOsBlockAll",
				NetworkDiagnosticAnchors.MacOsFirewall));
			return;
		}

		checks.Add(Check(NetworkDiagnosticChecks.Firewall,
			NetworkDiagnosticStatus.Pass,
			"MacOsOn",
			NetworkDiagnosticAnchors.MacOsFirewall));

		checks.Add(facts.HostEntry switch
		{
			MacOsAppFirewallEntry.Blocked => Check(NetworkDiagnosticChecks.Rule,
				NetworkDiagnosticStatus.Fail,
				"MacOsBlocked",
				NetworkDiagnosticAnchors.MacOsFirewall),
			MacOsAppFirewallEntry.Allowed => Check(NetworkDiagnosticChecks.Rule,
				NetworkDiagnosticStatus.Pass,
				"MacOsAllowed",
				NetworkDiagnosticAnchors.MacOsFirewall),
			_ when facts.AllowSignedSoftware && facts.HostDeveloperIdSigned => Check(NetworkDiagnosticChecks.Rule,
				NetworkDiagnosticStatus.Pass,
				"MacOsAllowedSigned",
				NetworkDiagnosticAnchors.MacOsFirewall),
			_ => Check(NetworkDiagnosticChecks.Rule,
				NetworkDiagnosticStatus.Warning,
				"MacOsNotListed",
				NetworkDiagnosticAnchors.MacOsFirewall)
		});
	}

	private static NetworkDiagnosticCheck LinuxCheck(LinuxFirewallFacts facts)
	{
		var outcome = (facts.UfwActive, facts.FirewalldActive) switch
		{
			(true, true) => "LinuxUfwAndFirewalld",
			(true, false) => "LinuxUfw",
			(false, true) => "LinuxFirewalld",
			_ => null
		};

		return outcome is null
			? Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Pass,
				"LinuxNone",
				NetworkDiagnosticAnchors.LinuxFirewall)
			: Check(NetworkDiagnosticChecks.Firewall,
				NetworkDiagnosticStatus.Warning,
				outcome,
				NetworkDiagnosticAnchors.LinuxFirewall);
	}

	private static WindowsFirewallProfiles ConnectProfiles(
		WindowsFirewallFacts facts,
		IReadOnlyList<LocalInterfaceAddress> connectAddresses)
	{
		var profiles = connectAddresses
			.Select(address => ProfileOf(facts, address))
			.OfType<WindowsFirewallProfiles>()
			.Aggregate(WindowsFirewallProfiles.None, (all, profile) => all | profile);

		if (profiles != WindowsFirewallProfiles.None)
		{
			return profiles;
		}

		return facts.CurrentProfiles != WindowsFirewallProfiles.None
			? facts.CurrentProfiles
			: WindowsFirewallProfiles.All;
	}

	private static WindowsFirewallProfiles? ProfileOf(WindowsFirewallFacts facts, LocalInterfaceAddress address)
	{
		return Guid.TryParse(address.AdapterId, out var id) && facts.AdapterProfiles.TryGetValue(id, out var profile)
			? profile
			: null;
	}

	private static bool Covers(WindowsFirewallRuleFacts rule, string programPath, IReadOnlyList<int> ports)
	{
		if (!string.IsNullOrWhiteSpace(rule.ApplicationName))
		{
			return string.Equals(NormalizePath(rule.ApplicationName),
				NormalizePath(programPath),
				StringComparison.OrdinalIgnoreCase);
		}

		return ports.Count > 0 && ports.All(port => PortListContains(rule.LocalPorts, port));
	}

	private static string NormalizePath(string path)
	{
		var expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
		return Path.IsPathFullyQualified(expanded) ? Path.GetFullPath(expanded) : expanded;
	}

	private static bool PortListContains(string? localPorts, int port)
	{
		if (string.IsNullOrWhiteSpace(localPorts))
		{
			return false;
		}

		foreach (var part in localPorts.Split(',',
			StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
		{
			if (part == "*")
			{
				return true;
			}

			var range = part.Split('-', StringSplitOptions.TrimEntries);
			if (range.Length == 1 && int.TryParse(range[0], CultureInfo.InvariantCulture, out var single))
			{
				if (single == port)
				{
					return true;
				}
			}
			else if (range.Length == 2
				&& int.TryParse(range[0], CultureInfo.InvariantCulture, out var low)
				&& int.TryParse(range[1], CultureInfo.InvariantCulture, out var high)
				&& port >= low
				&& port <= high)
			{
				return true;
			}
		}

		return false;
	}

	private static string Number(int value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}

	private static NetworkDiagnosticCheck Check(
		string id,
		NetworkDiagnosticStatus status,
		string outcome,
		string anchor,
		params (string Key, string Value)[] parameters)
	{
		return new NetworkDiagnosticCheck(id,
			status,
			outcome,
			parameters.ToDictionary(parameter => parameter.Key, parameter => parameter.Value),
			anchor);
	}
}
