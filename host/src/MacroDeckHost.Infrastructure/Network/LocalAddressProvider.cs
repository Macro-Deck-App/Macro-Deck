using System.Net;
using System.Net.Sockets;
using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Network.Discovery;
using MacroDeckHost.Application.Network.Tls;
using MacroDeckHost.Infrastructure.Network.Discovery;

namespace MacroDeckHost.Infrastructure.Network;

public sealed class LocalAddressProvider : ILocalAddressProvider, ILocalInterfaceAddressProvider
{
	private readonly INetworkInterfaceSnapshotProvider _interfaces;

	public LocalAddressProvider()
		: this(new NetworkInterfaceSnapshotProvider())
	{
	}

	public LocalAddressProvider(INetworkInterfaceSnapshotProvider interfaces)
	{
		_interfaces = interfaces;
	}

	public IReadOnlyList<IPAddress> GetReachableIpv4Addresses()
	{
		return GetInterfaceAddresses()
			.Where(address => address.Kind != NetworkAdapterKind.Loopback)
			.Select(address => address.Address)
			.Distinct()
			.ToList();
	}

	public IReadOnlyList<LocalInterfaceAddress> GetInterfaceAddresses()
	{
		return _interfaces.GetInterfaces()
			.Where(nic => nic.IsUp)
			.SelectMany(nic => nic.Ipv4Addresses
				.Where(address => address.AddressFamily == AddressFamily.InterNetwork)
				.Select(address => new LocalInterfaceAddress(address,
					nic.AdapterId,
					nic.Name,
					nic.Description,
					nic.Type,
					NetworkAdapterClassifier.Classify(nic, address))))
			.DistinctBy(address => address.Address)
			.ToList();
	}
}
