using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Services;

namespace MacroDeckHost.Application.Network.Diagnostics;

public interface INetworkDiagnosticsService
{
	Task<NetworkDiagnosticsReport> Run(CancellationToken cancellationToken);

	Task<FirewallFixOutcome> FixFirewall(CancellationToken cancellationToken);
}

public sealed class NetworkDiagnosticsService : INetworkDiagnosticsService
{
	private readonly IHostListenerState _listenerState;
	private readonly ILocalInterfaceAddressProvider _addresses;
	private readonly IHostFirewallInspector _inspector;
	private readonly IHostFirewallRuleInstaller _installer;
	private readonly IBuildEnvironment _build;
	private readonly string _programPath;
	private readonly TimeSpan _fixTimeout;
	private int _fixRunning;

	public NetworkDiagnosticsService(
		IHostListenerState listenerState,
		ILocalInterfaceAddressProvider addresses,
		IHostFirewallInspector inspector,
		IHostFirewallRuleInstaller installer,
		IBuildEnvironment build)
		: this(listenerState,
			addresses,
			inspector,
			installer,
			build,
			Environment.ProcessPath ?? string.Empty,
			TimeSpan.FromMinutes(2))
	{
	}

	public NetworkDiagnosticsService(
		IHostListenerState listenerState,
		ILocalInterfaceAddressProvider addresses,
		IHostFirewallInspector inspector,
		IHostFirewallRuleInstaller installer,
		IBuildEnvironment build,
		string programPath,
		TimeSpan fixTimeout)
	{
		_listenerState = listenerState;
		_addresses = addresses;
		_inspector = inspector;
		_installer = installer;
		_build = build;
		_programPath = programPath;
		_fixTimeout = fixTimeout;
	}

	public async Task<NetworkDiagnosticsReport> Run(CancellationToken cancellationToken)
	{
		var firewall = await _inspector.Inspect(_programPath, cancellationToken);

		return NetworkDiagnosticsEvaluator.Evaluate(_listenerState.PublicEndpoints,
			_listenerState.PublicListenerAvailable,
			_addresses.GetInterfaceAddresses(),
			firewall,
			_programPath,
			_installer.CanInstall(_programPath));
	}

	public async Task<FirewallFixOutcome> FixFirewall(CancellationToken cancellationToken)
	{
		if (Interlocked.Exchange(ref _fixRunning, 1) == 1)
		{
			return FirewallFixOutcome.Busy;
		}

		try
		{
			var report = await Run(cancellationToken);
			if (!report.FirewallFixAvailable)
			{
				return FirewallFixOutcome.NotAvailable;
			}

			var ruleName = _build.Channel == BuildChannel.Production ? "Macro Deck" : "Macro Deck Development";

			// The elevated process belongs to the user's UAC session and cannot be stopped from here, so a
			// timeout only stops waiting for it; running the same command twice is harmless.
			return await _installer.Install(_programPath, ruleName, cancellationToken)
				.WaitAsync(_fixTimeout, cancellationToken);
		}
		catch (TimeoutException)
		{
			return FirewallFixOutcome.TimedOut;
		}
		finally
		{
			Volatile.Write(ref _fixRunning, 0);
		}
	}
}
