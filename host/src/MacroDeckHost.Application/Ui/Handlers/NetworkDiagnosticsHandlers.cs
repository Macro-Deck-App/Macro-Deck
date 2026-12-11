using MacroDeckHost.Application.Network.Diagnostics;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Settings;

namespace MacroDeckHost.Application.Ui.Handlers;

public class GetNetworkDiagnosticsRequestMessageHandler
	: IUiTransportMessageHandler<GetNetworkDiagnosticsRequest, GetNetworkDiagnosticsResponse>
{
	private readonly INetworkDiagnosticsService _diagnostics;

	public GetNetworkDiagnosticsRequestMessageHandler(INetworkDiagnosticsService diagnostics)
	{
		_diagnostics = diagnostics;
	}

	public async ValueTask<GetNetworkDiagnosticsResponse> Handle(
		GetNetworkDiagnosticsRequest request,
		CancellationToken cancellationToken)
	{
		return NetworkDiagnosticsMapper.ToResponse(await _diagnostics.Run(cancellationToken));
	}
}

public class FixNetworkFirewallRequestMessageHandler
	: IUiTransportMessageHandler<FixNetworkFirewallRequest, FixNetworkFirewallResponse>
{
	private readonly INetworkDiagnosticsService _diagnostics;

	public FixNetworkFirewallRequestMessageHandler(INetworkDiagnosticsService diagnostics)
	{
		_diagnostics = diagnostics;
	}

	public async ValueTask<FixNetworkFirewallResponse> Handle(
		FixNetworkFirewallRequest request,
		CancellationToken cancellationToken)
	{
		var outcome = await _diagnostics.FixFirewall(cancellationToken);

		return new FixNetworkFirewallResponse
		{
			Outcome = NetworkDiagnosticsMapper.Camel(outcome.ToString()),
			Diagnostics = NetworkDiagnosticsMapper.ToResponse(await _diagnostics.Run(cancellationToken))
		};
	}
}

internal static class NetworkDiagnosticsMapper
{
	public static GetNetworkDiagnosticsResponse ToResponse(NetworkDiagnosticsReport report)
	{
		return new GetNetworkDiagnosticsResponse
		{
			Checks = report.Checks
				.Select(check => new NetworkDiagnosticCheckDto
				{
					Id = check.Id,
					Status = Camel(check.Status.ToString()),
					Outcome = check.Outcome,
					Parameters = new Dictionary<string, string>(check.Parameters),
					DocsAnchor = check.DocsAnchor
				})
				.ToList(),
			Addresses = report.Addresses
				.Select(row => new NetworkDiagnosticAddressDto
				{
					Address = row.Address.Address.ToString(),
					AdapterName = row.Address.AdapterName,
					AdapterDescription = row.Address.AdapterDescription,
					Kind = Camel(row.Address.Kind.ToString()),
					OfferedToDevices = row.OfferedToDevices,
					Profile = row.Profile is { } profile ? NetworkDiagnosticsEvaluator.FormatProfiles(profile) : null
				})
				.ToList(),
			FirewallFixAvailable = report.FirewallFixAvailable
		};
	}

	public static string Camel(string value)
	{
		return value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value[1..];
	}
}
