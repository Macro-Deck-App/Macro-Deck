using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Network.Discovery;
using MacroDeckHost.Application.Network.Tls;
using MacroDeckHost.Infrastructure.Network.Discovery;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MacroDeckHost.Infrastructure.Network.Tls;

public static class PublicTlsServiceCollectionExtensions
{
	public static IServiceCollection AddPublicTlsCertificateStore(this IServiceCollection services)
	{
		services.TryAddSingleton<INetworkInterfaceSnapshotProvider, NetworkInterfaceSnapshotProvider>();
		services.AddSingleton<LocalAddressProvider>(provider =>
			new LocalAddressProvider(provider.GetRequiredService<INetworkInterfaceSnapshotProvider>()));
		services.AddSingleton<ILocalAddressProvider>(provider => provider.GetRequiredService<LocalAddressProvider>());
		services.AddSingleton<ILocalInterfaceAddressProvider>(provider =>
			provider.GetRequiredService<LocalAddressProvider>());
		services.AddSingleton<IHostNameProvider, HostNameProvider>();
		services.AddSingleton<IPublicTlsCertificateStore, FilePublicTlsCertificateStore>();
		services.AddSingleton<PublicTlsBootstrapper>();
		return services;
	}
}
