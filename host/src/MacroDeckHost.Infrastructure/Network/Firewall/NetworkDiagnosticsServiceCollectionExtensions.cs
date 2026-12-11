using MacroDeckHost.Application.Network.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

public static class NetworkDiagnosticsServiceCollectionExtensions
{
	public static IServiceCollection AddNetworkDiagnostics(this IServiceCollection services)
	{
		services.AddSingleton<IHostFirewallInspector, HostFirewallInspector>();
		services.AddSingleton<IHostFirewallRuleInstaller>(_ => OperatingSystem.IsWindows()
			? new WindowsFirewallRuleInstaller()
			: new UnsupportedFirewallRuleInstaller());
		services.AddSingleton<INetworkDiagnosticsService, NetworkDiagnosticsService>();
		return services;
	}
}
