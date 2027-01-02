using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class SignOutAccountRequestMessageHandler
	: IUiTransportMessageHandler<SignOutAccountRequest, SignOutAccountResponse>
{
	private readonly IAccountSessionService _sessionService;

	public SignOutAccountRequestMessageHandler(IAccountSessionService sessionService)
	{
		_sessionService = sessionService;
	}

	public async ValueTask<SignOutAccountResponse> Handle(
		SignOutAccountRequest request,
		CancellationToken cancellationToken)
	{
		await _sessionService.SignOut(cancellationToken);
		return new SignOutAccountResponse();
	}
}
