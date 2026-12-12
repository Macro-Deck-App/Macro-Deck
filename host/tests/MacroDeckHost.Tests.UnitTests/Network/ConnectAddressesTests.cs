using System.Net;
using System.Net.NetworkInformation;
using MacroDeckHost.Application.Network;

namespace MacroDeckHost.Tests.UnitTests.Network;

[TestFixture]
internal sealed class ConnectAddressesTests
{
	[Test]
	public void Only_lan_addresses_are_offered_while_one_exists()
	{
		var selection = ConnectAddresses.Select([
			Address("192.168.20.13", NetworkAdapterKind.Lan),
			Address("100.123.95.52", NetworkAdapterKind.Vpn),
			Address("172.27.48.1", NetworkAdapterKind.Virtual),
			Address("169.254.3.4", NetworkAdapterKind.LinkLocal)
		]);

		Assert.Multiple(() =>
		{
			Assert.That(selection.Addresses.Select(address => address.Address.ToString()),
				Is.EqualTo(new[] { "192.168.20.13" }));
			Assert.That(selection.UsedFallback, Is.False);
		});
	}

	[Test]
	public void Every_reachable_address_is_offered_when_no_lan_address_exists()
	{
		var selection = ConnectAddresses.Select([
			Address("127.0.0.1", NetworkAdapterKind.Loopback),
			Address("100.123.95.52", NetworkAdapterKind.Vpn),
			Address("172.27.48.1", NetworkAdapterKind.Virtual)
		]);

		Assert.Multiple(() =>
		{
			Assert.That(selection.Addresses.Select(address => address.Address.ToString()),
				Is.EqualTo(new[] { "100.123.95.52", "172.27.48.1" }));
			Assert.That(selection.UsedFallback, Is.True);
		});
	}

	[Test]
	public void Nothing_is_offered_without_any_address()
	{
		var selection = ConnectAddresses.Select([]);

		Assert.Multiple(() =>
		{
			Assert.That(selection.Addresses, Is.Empty);
			Assert.That(selection.UsedFallback, Is.False);
		});
	}

	internal static LocalInterfaceAddress Address(string address, NetworkAdapterKind kind, string adapterId = "")
	{
		return new LocalInterfaceAddress(IPAddress.Parse(address),
			adapterId,
			kind.ToString(),
			kind.ToString(),
			NetworkInterfaceType.Ethernet,
			kind);
	}
}
