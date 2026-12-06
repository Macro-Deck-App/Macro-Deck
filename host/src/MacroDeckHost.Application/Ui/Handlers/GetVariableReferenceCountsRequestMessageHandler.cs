using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Variables;
using MacroDeckHost.Application.Variables.References;

namespace MacroDeckHost.Application.Ui.Handlers;

public class GetVariableReferenceCountsRequestMessageHandler
	: IUiTransportMessageHandler<GetVariableReferenceCountsRequest, GetVariableReferenceCountsResponse>
{
	private readonly IVariableReferenceFinder _finder;
	private readonly IAppPreferenceService _preferences;
	private readonly StartupReadiness _readiness;

	public GetVariableReferenceCountsRequestMessageHandler(
		IVariableReferenceFinder finder,
		IAppPreferenceService preferences,
		StartupReadiness readiness)
	{
		_finder = finder;
		_preferences = preferences;
		_readiness = readiness;
	}

	public async ValueTask<GetVariableReferenceCountsResponse> Handle(
		GetVariableReferenceCountsRequest request,
		CancellationToken cancellationToken)
	{
		await _readiness.WhenReady.WaitAsync(cancellationToken);

		var appearance = await _preferences.GetAppearance();
		var counts = _finder.CountAll(appearance.AccentColorSource);

		return new GetVariableReferenceCountsResponse
		{
			Success = true,
			Counts = counts.ToDictionary(pair => pair.Key.ToString(), pair => pair.Value)
		};
	}
}
