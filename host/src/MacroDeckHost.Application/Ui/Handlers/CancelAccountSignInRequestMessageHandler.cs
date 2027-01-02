using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class CancelAccountSignInRequestMessageHandler
	: IUiTransportMessageHandler<CancelAccountSignInRequest, CancelAccountSignInResponse>
{
	private readonly IAccountSessionService _sessionService;

	public CancelAccountSignInRequestMessageHandler(IAccountSessionService sessionService)
	{
		_sessionService = sessionService;
	}

	public async ValueTask<CancelAccountSignInResponse> Handle(
		CancelAccountSignInRequest request,
		CancellationToken cancellationToken)
	{
		await _sessionService.CancelSignIn(cancellationToken);
		return new CancelAccountSignInResponse();
	}
}
