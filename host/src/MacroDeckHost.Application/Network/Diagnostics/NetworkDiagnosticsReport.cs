namespace MacroDeckHost.Application.Network.Diagnostics;

public enum NetworkDiagnosticStatus
{
	Pass,
	Warning,
	Fail
}

public sealed record NetworkDiagnosticCheck(
	string Id,
	NetworkDiagnosticStatus Status,
	string Outcome,
	IReadOnlyDictionary<string, string> Parameters,
	string DocsAnchor);

public sealed record NetworkDiagnosticAddress(
	LocalInterfaceAddress Address,
	bool OfferedToDevices,
	WindowsFirewallProfiles? Profile);

public sealed record NetworkDiagnosticsReport(
	IReadOnlyList<NetworkDiagnosticCheck> Checks,
	IReadOnlyList<NetworkDiagnosticAddress> Addresses,
	bool FirewallFixAvailable);

public static class NetworkDiagnosticChecks
{
	public const string Listener = "listener";
	public const string Addresses = "addresses";
	public const string Firewall = "firewall";
	public const string Rule = "rule";
}

public static class NetworkDiagnosticAnchors
{
	public const string Overview = "check-the-network-in-macro-deck";
	public const string NotListening = "macro-deck-is-not-listening-on-its-port";
	public const string DeviceCannotConnect = "a-device-cannot-connect";
	public const string AddressesNotInQrCode = "some-addresses-are-not-in-the-qr-code";
	public const string WindowsFirewall = "windows-firewall-blocks-macro-deck";
	public const string OtherFirewall = "another-program-manages-the-firewall";
	public const string MacOsFirewall = "the-macos-firewall-blocks-macro-deck";
	public const string LinuxFirewall = "a-linux-firewall-blocks-macro-deck";

	public static IReadOnlyList<string> All { get; } =
	[
		Overview, NotListening, DeviceCannotConnect, AddressesNotInQrCode, WindowsFirewall, OtherFirewall,
		MacOsFirewall, LinuxFirewall
	];
}
