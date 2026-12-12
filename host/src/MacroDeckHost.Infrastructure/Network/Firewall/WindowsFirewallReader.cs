using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using MacroDeckHost.Application.Network.Diagnostics;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

[SupportedOSPlatform("windows")]
internal static class WindowsFirewallReader
{
	private static readonly int[] _profiles =
	[
		WindowsFirewallInterop.ProfileDomain, WindowsFirewallInterop.ProfilePrivate,
		WindowsFirewallInterop.ProfilePublic
	];

	public static WindowsFirewallFacts Read()
	{
		var policy = (INetFwPolicy2)CreateInstance(WindowsFirewallInterop.FirewallPolicyClassId);
		try
		{
			var enabled = WindowsFirewallProfiles.None;
			var blockAll = WindowsFirewallProfiles.None;
			var defaultAllow = WindowsFirewallProfiles.None;
			foreach (var profile in _profiles)
			{
				if (policy.GetFirewallEnabled(profile))
				{
					enabled |= ToProfiles(profile);
				}

				if (policy.GetBlockAllInboundTraffic(profile))
				{
					blockAll |= ToProfiles(profile);
				}

				if (policy.GetDefaultInboundAction(profile) == WindowsFirewallInterop.ActionAllow)
				{
					defaultAllow |= ToProfiles(profile);
				}
			}

			return new WindowsFirewallFacts(ToProfiles(policy.GetCurrentProfileTypes()),
				enabled,
				blockAll,
				defaultAllow,
				policy.GetLocalPolicyModifyState() != WindowsFirewallInterop.ModifyStateOk,
				SecurityCenterFirewallHealthy(),
				ReadRules(policy),
				ReadAdapterProfiles());
		}
		finally
		{
			Marshal.ReleaseComObject(policy);
		}
	}

	private static List<WindowsFirewallRuleFacts> ReadRules(INetFwPolicy2 policy)
	{
		var rules = new List<WindowsFirewallRuleFacts>();
		var collection = policy.GetRules();
		var enumerator = (IEnumVARIANT)collection.GetNewEnum();
		var item = new object[1];
		try
		{
			while (enumerator.Next(1, item, IntPtr.Zero) == 0)
			{
				var rule = (INetFwRule)item[0];
				try
				{
					if (rule.GetDirection() == WindowsFirewallInterop.DirectionInbound)
					{
						rules.Add(new WindowsFirewallRuleFacts(rule.GetEnabled(),
							true,
							rule.GetAction() == WindowsFirewallInterop.ActionAllow,
							ToProfiles(rule.GetProfiles()),
							ToProtocol(rule.GetProtocol()),
							rule.GetApplicationName(),
							rule.GetLocalPorts()));
					}
				}
				finally
				{
					Marshal.ReleaseComObject(rule);
				}
			}
		}
		finally
		{
			Marshal.ReleaseComObject(enumerator);
			Marshal.ReleaseComObject(collection);
		}

		return rules;
	}

	private static Dictionary<Guid, WindowsFirewallProfiles> ReadAdapterProfiles()
	{
		var profiles = new Dictionary<Guid, WindowsFirewallProfiles>();
		var manager = (INetworkListManager)CreateInstance(WindowsFirewallInterop.NetworkListManagerClassId);
		try
		{
			var connections = manager.GetNetworkConnections();
			try
			{
				while (connections.Next(1, out var connection, out var fetched) == 0
					&& fetched == 1
					&& connection is not null)
				{
					try
					{
						var network = connection.GetNetwork();
						try
						{
							profiles[connection.GetAdapterId()] = network.GetCategory() switch
							{
								WindowsFirewallInterop.CategoryPrivate => WindowsFirewallProfiles.Private,
								WindowsFirewallInterop.CategoryDomainAuthenticated => WindowsFirewallProfiles.Domain,
								_ => WindowsFirewallProfiles.Public
							};
						}
						finally
						{
							Marshal.ReleaseComObject(network);
						}
					}
					finally
					{
						Marshal.ReleaseComObject(connection);
					}
				}
			}
			finally
			{
				Marshal.ReleaseComObject(connections);
			}
		}
		finally
		{
			Marshal.ReleaseComObject(manager);
		}

		return profiles;
	}

	private static bool SecurityCenterFirewallHealthy()
	{
		try
		{
			var result = WindowsFirewallInterop.WscGetSecurityProviderHealth(
				WindowsFirewallInterop.SecurityProviderFirewall,
				out var health);
			return result == 0 && health == WindowsFirewallInterop.SecurityProviderHealthGood;
		}
		catch (DllNotFoundException)
		{
			return false;
		}
	}

	private static object CreateInstance(Guid classId)
	{
		var type = Type.GetTypeFromCLSID(classId, true)!;
		return Activator.CreateInstance(type)!;
	}

	private static WindowsFirewallProfiles ToProfiles(int mask)
	{
		if (mask == WindowsFirewallInterop.ProfileAll)
		{
			return WindowsFirewallProfiles.All;
		}

		return (WindowsFirewallProfiles)(mask & (int)WindowsFirewallProfiles.All);
	}

	private static WindowsFirewallProtocol ToProtocol(int protocol)
	{
		return protocol switch
		{
			WindowsFirewallInterop.ProtocolTcp => WindowsFirewallProtocol.Tcp,
			WindowsFirewallInterop.ProtocolAny => WindowsFirewallProtocol.Any,
			_ => WindowsFirewallProtocol.Other
		};
	}
}
