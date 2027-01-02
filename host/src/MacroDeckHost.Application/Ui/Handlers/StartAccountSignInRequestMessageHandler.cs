using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class StartAccountSignInRequestMessageHandler
	: IUiTransportMessageHandler<StartAccountSignInRequest, StartAccountSignInResponse>
{
	private readonly IAccountSessionService _sessionService;

	public StartAccountSignInRequestMessageHandler(IAccountSessionService sessionService)
	{
		_sessionService = sessionService;
	}

	public async ValueTask<StartAccountSignInResponse> Handle(
		StartAccountSignInRequest request,
		CancellationToken cancellationToken)
	{
		var start = await _sessionService.StartSignIn(cancellationToken);

		return new StartAccountSignInResponse
		{
			VerificationUriComplete = start.VerificationUriComplete.ToString(),
			VerificationUri = start.VerificationUri.ToString(),
			UserCode = start.UserCode,
			ExpiresAtUtc = start.ExpiresAtUtc
		};
	}
}
