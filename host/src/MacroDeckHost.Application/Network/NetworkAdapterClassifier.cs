using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using MacroDeckHost.Application.Network.Discovery;

namespace MacroDeckHost.Application.Network;

public enum NetworkAdapterKind
{
	Lan,
	Virtual,
	Container,
	Vpn,
	LinkLocal,
	Loopback
}

public static class NetworkAdapterClassifier
{
	private static readonly string[] _vpnNamePrefixes = ["utun", "tun", "tap", "wg", "zt", "tailscale", "ipsec"];

	private static readonly string[] _vpnDescriptionMarkers =
	[
		"TAP-", "WireGuard", "Tailscale", "ZeroTier", "OpenVPN"
	];

	private static readonly string[] _containerNamePrefixes = ["docker", "br-", "veth"];

	private static readonly string[] _containerDescriptionMarkers = ["Docker"];

	private static readonly string[] _virtualNamePrefixes =
	[
		"vEthernet", "virbr", "vmnet", "bridge", "awdl", "llw", "anpi"
	];

	private static readonly string[] _virtualDescriptionMarkers =
	[
		"Hyper-V", "WSL", "VirtualBox", "VMware", "Virtual"
	];

	public static NetworkAdapterKind ClassifyInterface(NetworkInterfaceSnapshot nic)
	{
		if (nic.Type == NetworkInterfaceType.Loopback || Contains(nic.Description, ["Loopback"]))
		{
			return NetworkAdapterKind.Loopback;
		}

		if (nic.Type is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp
			|| StartsWith(nic.Name, _vpnNamePrefixes)
			|| Contains(nic.Description, _vpnDescriptionMarkers))
		{
			return NetworkAdapterKind.Vpn;
		}

		// vEthernet has to win over the veth prefix of container interfaces.
		if (StartsWith(nic.Name, _virtualNamePrefixes))
		{
			return NetworkAdapterKind.Virtual;
		}

		if (StartsWith(nic.Name, _containerNamePrefixes) || Contains(nic.Description, _containerDescriptionMarkers))
		{
			return NetworkAdapterKind.Container;
		}

		if (Contains(nic.Description, _virtualDescriptionMarkers))
		{
			return NetworkAdapterKind.Virtual;
		}

		return NetworkAdapterKind.Lan;
	}

	public static NetworkAdapterKind Classify(NetworkInterfaceSnapshot nic, IPAddress address)
	{
		var kind = ClassifyInterface(nic);
		if (kind != NetworkAdapterKind.Lan)
		{
			return kind;
		}

		if (IPAddress.IsLoopback(address))
		{
			return NetworkAdapterKind.Loopback;
		}

		return IsLinkLocal(address) ? NetworkAdapterKind.LinkLocal : NetworkAdapterKind.Lan;
	}

	public static bool IsLinkLocal(IPAddress address)
	{
		if (address.AddressFamily != AddressFamily.InterNetwork)
		{
			return false;
		}

		var bytes = address.GetAddressBytes();
		return bytes[0] == 169 && bytes[1] == 254;
	}

	private static bool StartsWith(string value, string[] prefixes)
	{
		return prefixes.Any(prefix => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
	}

	private static bool Contains(string value, string[] markers)
	{
		return markers.Any(marker => value.Contains(marker, StringComparison.OrdinalIgnoreCase));
	}
}
