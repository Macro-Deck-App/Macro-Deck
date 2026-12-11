namespace MacroDeckHost.Application.Ui.Transport.Messages.Settings;

public class NetworkDiagnosticCheckDto
{
	public string Id { get; set; } = string.Empty;

	public string Status { get; set; } = string.Empty;

	public string Outcome { get; set; } = string.Empty;

	public Dictionary<string, string> Parameters { get; set; } = [];

	public string DocsAnchor { get; set; } = string.Empty;
}

public class NetworkDiagnosticAddressDto
{
	public string Address { get; set; } = string.Empty;

	public string AdapterName { get; set; } = string.Empty;

	public string AdapterDescription { get; set; } = string.Empty;

	public string Kind { get; set; } = string.Empty;

	public bool OfferedToDevices { get; set; }

	public string? Profile { get; set; }
}

public class GetNetworkDiagnosticsResponse
{
	public List<NetworkDiagnosticCheckDto> Checks { get; set; } = [];

	public List<NetworkDiagnosticAddressDto> Addresses { get; set; } = [];

	public bool FirewallFixAvailable { get; set; }
}

public class FixNetworkFirewallResponse
{
	public string Outcome { get; set; } = string.Empty;

	public GetNetworkDiagnosticsResponse Diagnostics { get; set; } = new();
}
