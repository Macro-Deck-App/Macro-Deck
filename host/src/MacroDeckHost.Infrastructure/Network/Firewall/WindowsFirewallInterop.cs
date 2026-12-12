using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MacroDeckHost.Infrastructure.Network.Firewall;

// The vtables below follow netfw.h and netlistmgr.h member for member: a COM interface is bound by slot
// order, so every member up to the last one used is declared even when nothing calls it.
[SupportedOSPlatform("windows")]
internal static class WindowsFirewallInterop
{
	public const int ProfileDomain = 1;
	public const int ProfilePrivate = 2;
	public const int ProfilePublic = 4;
	public const int ProfileAll = 0x7FFFFFFF;
	public const int DirectionInbound = 1;
	public const int ActionAllow = 1;
	public const int ProtocolTcp = 6;
	public const int ProtocolAny = 256;
	public const int ModifyStateOk = 0;
	public const int SecurityProviderFirewall = 1;
	public const int SecurityProviderHealthGood = 0;
	public const int CategoryPublic = 0;
	public const int CategoryPrivate = 1;
	public const int CategoryDomainAuthenticated = 2;

	public static readonly Guid FirewallPolicyClassId = new("E2B3C97F-6AE1-41AC-817A-F6F92166D7DD");
	public static readonly Guid NetworkListManagerClassId = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

	[DllImport("wscapi.dll")]
	public static extern int WscGetSecurityProviderHealth(int providers, out int health);
}

[ComImport]
[Guid("98325047-C671-4174-8D81-DEFCD3F03186")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwPolicy2
{
	int GetCurrentProfileTypes();

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetFirewallEnabled(int profileType);

	void SetFirewallEnabled(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool enabled);

	object GetExcludedInterfaces(int profileType);

	void SetExcludedInterfaces(int profileType, object interfaces);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetBlockAllInboundTraffic(int profileType);

	void SetBlockAllInboundTraffic(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool block);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetNotificationsDisabled(int profileType);

	void SetNotificationsDisabled(int profileType, [MarshalAs(UnmanagedType.VariantBool)] bool disabled);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetUnicastResponsesToMulticastBroadcastDisabled(int profileType);

	void SetUnicastResponsesToMulticastBroadcastDisabled(
		int profileType,
		[MarshalAs(UnmanagedType.VariantBool)] bool disabled);

	INetFwRules GetRules();

	[return: MarshalAs(UnmanagedType.IDispatch)]
	object GetServiceRestriction();

	void EnableRuleGroup(
		int profileTypes,
		[MarshalAs(UnmanagedType.BStr)] string group,
		[MarshalAs(UnmanagedType.VariantBool)] bool enable);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool IsRuleGroupEnabled(int profileTypes, [MarshalAs(UnmanagedType.BStr)] string group);

	void RestoreLocalFirewallDefaults();

	int GetDefaultInboundAction(int profileType);

	void SetDefaultInboundAction(int profileType, int action);

	int GetDefaultOutboundAction(int profileType);

	void SetDefaultOutboundAction(int profileType, int action);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetIsRuleGroupCurrentlyEnabled([MarshalAs(UnmanagedType.BStr)] string group);

	int GetLocalPolicyModifyState();
}

[ComImport]
[Guid("9C4C6277-5027-441E-AFAE-CA1F542DA009")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwRules
{
	int GetCount();

	void Add([MarshalAs(UnmanagedType.Interface)] INetFwRule rule);

	void Remove([MarshalAs(UnmanagedType.BStr)] string name);

	INetFwRule Item([MarshalAs(UnmanagedType.BStr)] string name);

	[return: MarshalAs(UnmanagedType.IUnknown)]
	object GetNewEnum();
}

[ComImport]
[Guid("AF230D27-BABA-4E42-ACED-F524F22CFCE2")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetFwRule
{
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetName();

	void SetName([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string GetDescription();

	void SetDescription([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetApplicationName();

	void SetApplicationName([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetServiceName();

	void SetServiceName([MarshalAs(UnmanagedType.BStr)] string value);

	int GetProtocol();

	void SetProtocol(int value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetLocalPorts();

	void SetLocalPorts([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetRemotePorts();

	void SetRemotePorts([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetLocalAddresses();

	void SetLocalAddresses([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetRemoteAddresses();

	void SetRemoteAddresses([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetIcmpTypesAndCodes();

	void SetIcmpTypesAndCodes([MarshalAs(UnmanagedType.BStr)] string value);

	int GetDirection();

	void SetDirection(int value);

	object GetInterfaces();

	void SetInterfaces(object value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetInterfaceTypes();

	void SetInterfaceTypes([MarshalAs(UnmanagedType.BStr)] string value);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetEnabled();

	void SetEnabled([MarshalAs(UnmanagedType.VariantBool)] bool value);

	[return: MarshalAs(UnmanagedType.BStr)]
	string? GetGrouping();

	void SetGrouping([MarshalAs(UnmanagedType.BStr)] string value);

	int GetProfiles();

	void SetProfiles(int value);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetEdgeTraversal();

	void SetEdgeTraversal([MarshalAs(UnmanagedType.VariantBool)] bool value);

	int GetAction();
}

[ComImport]
[Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkListManager
{
	[return: MarshalAs(UnmanagedType.Interface)]
	object GetNetworks(int flags);

	[return: MarshalAs(UnmanagedType.Interface)]
	object GetNetwork(Guid networkId);

	IEnumNetworkConnections GetNetworkConnections();
}

[ComImport]
[Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface IEnumNetworkConnections
{
	[return: MarshalAs(UnmanagedType.IUnknown)]
	object GetNewEnum();

	[PreserveSig]
	int Next(int count, [MarshalAs(UnmanagedType.Interface)] out INetworkConnection? connection, out int fetched);
}

[ComImport]
[Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkConnection
{
	INetwork GetNetwork();

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetIsConnectedToInternet();

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetIsConnected();

	int GetConnectivity();

	Guid GetConnectionId();

	Guid GetAdapterId();
}

[ComImport]
[Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B")]
[InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetwork
{
	[return: MarshalAs(UnmanagedType.BStr)]
	string GetName();

	void SetName([MarshalAs(UnmanagedType.BStr)] string name);

	[return: MarshalAs(UnmanagedType.BStr)]
	string GetDescription();

	void SetDescription([MarshalAs(UnmanagedType.BStr)] string description);

	Guid GetNetworkId();

	int GetDomainType();

	[return: MarshalAs(UnmanagedType.Interface)]
	object GetNetworkConnections();

	void GetTimeCreatedAndConnected(
		out int createdLow,
		out int createdHigh,
		out int connectedLow,
		out int connectedHigh);

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetIsConnectedToInternet();

	[return: MarshalAs(UnmanagedType.VariantBool)]
	bool GetIsConnected();

	int GetConnectivity();

	int GetCategory();
}
