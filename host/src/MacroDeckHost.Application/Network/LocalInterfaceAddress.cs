using System.Net;
using System.Net.NetworkInformation;

namespace MacroDeckHost.Application.Network;

public sealed record LocalInterfaceAddress(
	IPAddress Address,
	string AdapterId,
	string AdapterName,
	string AdapterDescription,
	NetworkInterfaceType AdapterType,
	NetworkAdapterKind Kind);

public sealed record ConnectAddressSelection(IReadOnlyList<LocalInterfaceAddress> Addresses, bool UsedFallback);

public interface ILocalInterfaceAddressProvider
{
	IReadOnlyList<LocalInterfaceAddress> GetInterfaceAddresses();
}

public static class ConnectAddresses
{
	public static ConnectAddressSelection Select(IReadOnlyList<LocalInterfaceAddress> addresses)
	{
		var reachable = addresses.Where(address => address.Kind != NetworkAdapterKind.Loopback).ToList();
		var lan = reachable.Where(address => address.Kind == NetworkAdapterKind.Lan).ToList();

		// A host that only has a bridge, a VPN or a Hyper-V guest adapter must still offer something to scan.
		return lan.Count > 0
			? new ConnectAddressSelection(lan, false)
			: new ConnectAddressSelection(reachable, reachable.Count > 0);
	}
}
