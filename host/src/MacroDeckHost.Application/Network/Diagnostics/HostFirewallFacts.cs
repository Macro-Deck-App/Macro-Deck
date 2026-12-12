namespace MacroDeckHost.Application.Network.Diagnostics;

[Flags]
public enum WindowsFirewallProfiles
{
	None = 0,
	Domain = 1,
	Private = 2,
	Public = 4,
	All = Domain | Private | Public
}

public enum WindowsFirewallProtocol
{
	Tcp,
	Any,
	Other
}

public sealed record WindowsFirewallRuleFacts(
	bool Enabled,
	bool Inbound,
	bool Allow,
	WindowsFirewallProfiles Profiles,
	WindowsFirewallProtocol Protocol,
	string? ApplicationName,
	string? LocalPorts);

public sealed record WindowsFirewallFacts(
	WindowsFirewallProfiles CurrentProfiles,
	WindowsFirewallProfiles EnabledProfiles,
	WindowsFirewallProfiles BlockAllInboundProfiles,
	WindowsFirewallProfiles DefaultInboundAllowProfiles,
	bool LocalRulesIgnoredByPolicy,
	bool SecurityCenterFirewallHealthy,
	IReadOnlyList<WindowsFirewallRuleFacts> Rules,
	IReadOnlyDictionary<Guid, WindowsFirewallProfiles> AdapterProfiles);

public enum MacOsAppFirewallEntry
{
	NotListed,
	Allowed,
	Blocked
}

public sealed record MacOsFirewallFacts(
	bool Enabled,
	bool BlockAllIncoming,
	bool AllowSignedSoftware,
	MacOsAppFirewallEntry HostEntry,
	bool HostDeveloperIdSigned);

public sealed record LinuxFirewallFacts(bool UfwActive, bool FirewalldActive);

public sealed record HostFirewallFacts
{
	public WindowsFirewallFacts? Windows { get; init; }

	public MacOsFirewallFacts? MacOs { get; init; }

	public LinuxFirewallFacts? Linux { get; init; }

	public bool Unreadable { get; init; }

	public bool Unsupported { get; init; }

	public static HostFirewallFacts NotSupported { get; } = new() { Unsupported = true };

	public static HostFirewallFacts CouldNotBeRead { get; } = new() { Unreadable = true };
}

public interface IHostFirewallInspector
{
	Task<HostFirewallFacts> Inspect(string programPath, CancellationToken cancellationToken);
}

public enum FirewallFixOutcome
{
	Fixed,
	Declined,
	Failed,
	TimedOut,
	Busy,
	NotAvailable
}

public interface IHostFirewallRuleInstaller
{
	bool CanInstall(string programPath);

	Task<FirewallFixOutcome> Install(string programPath, string ruleName, CancellationToken cancellationToken);
}
