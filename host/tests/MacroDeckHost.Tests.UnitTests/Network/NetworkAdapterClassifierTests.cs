using System.Net;
using System.Net.NetworkInformation;
using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Network.Discovery;

namespace MacroDeckHost.Tests.UnitTests.Network;

[TestFixture]
internal sealed class NetworkAdapterClassifierTests
{
	[TestCase("Ethernet", "Intel(R) Ethernet Connection I219-V", NetworkInterfaceType.Ethernet)]
	[TestCase("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", NetworkInterfaceType.Wireless80211)]
	[TestCase("en0", "en0", NetworkInterfaceType.Ethernet)]
	public void A_physical_adapter_is_lan(string name, string description, NetworkInterfaceType type)
	{
		Assert.That(Classify(name, description, type, "192.168.1.20"), Is.EqualTo(NetworkAdapterKind.Lan));
	}

	[TestCase("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", NetworkAdapterKind.Virtual)]
	[TestCase("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter #2", NetworkAdapterKind.Virtual)]
	[TestCase("VirtualBox Host-Only Network", "VirtualBox Host-Only Ethernet Adapter", NetworkAdapterKind.Virtual)]
	[TestCase("docker0", "docker0", NetworkAdapterKind.Container)]
	[TestCase("br-3f2a9c1d7e44", "br-3f2a9c1d7e44", NetworkAdapterKind.Container)]
	[TestCase("Tailscale", "Tailscale Tunnel", NetworkAdapterKind.Vpn)]
	[TestCase("utun4", "utun4", NetworkAdapterKind.Vpn)]
	[TestCase("ZeroTier One [8056c2e21c000001]", "ZeroTier Virtual Port", NetworkAdapterKind.Vpn)]
	[TestCase("OpenVPN Connect", "TAP-Windows Adapter V9", NetworkAdapterKind.Vpn)]
	public void A_virtual_container_or_vpn_adapter_is_not_lan(
		string name,
		string description,
		NetworkAdapterKind expected)
	{
		Assert.That(Classify(name, description, NetworkInterfaceType.Ethernet, "172.20.0.1"), Is.EqualTo(expected));
	}

	[Test]
	public void A_tunnel_interface_type_is_a_vpn_whatever_its_name()
	{
		Assert.That(Classify("corp", "Corporate", NetworkInterfaceType.Tunnel, "10.8.0.2"),
			Is.EqualTo(NetworkAdapterKind.Vpn));
	}

	[Test]
	public void A_self_assigned_address_on_a_lan_adapter_is_link_local()
	{
		Assert.That(Classify("Ethernet", "Realtek PCIe GbE", NetworkInterfaceType.Ethernet, "169.254.12.7"),
			Is.EqualTo(NetworkAdapterKind.LinkLocal));
	}

	[Test]
	public void The_loopback_adapter_is_loopback()
	{
		Assert.That(Classify("lo0", "lo0", NetworkInterfaceType.Loopback, "127.0.0.1"),
			Is.EqualTo(NetworkAdapterKind.Loopback));
	}

	private static NetworkAdapterKind Classify(
		string name,
		string description,
		NetworkInterfaceType type,
		string address)
	{
		var nic = new NetworkInterfaceSnapshot(3, name, description, type, true, [IPAddress.Parse(address)]);
		return NetworkAdapterClassifier.Classify(nic, IPAddress.Parse(address));
	}
}
