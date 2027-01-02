using System.Text.Json;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class GetAccountSessionRequestMessageHandler
	: IUiTransportMessageHandler<GetAccountSessionRequest, GetAccountSessionResponse>
{
	private readonly IAccountSessionService _sessionService;
	private readonly IAccountAvatarCache _avatarCache;
	private readonly AccountEndpoints _endpoints;

	public GetAccountSessionRequestMessageHandler(
		IAccountSessionService sessionService,
		IAccountAvatarCache avatarCache,
		AccountEndpoints endpoints)
	{
		_sessionService = sessionService;
		_avatarCache = avatarCache;
		_endpoints = endpoints;
	}

	// Must never trigger a refresh: this handler only reads the current snapshot. Refreshing here would
	// change state, broadcast a change notification, and re-enter this very handler through the client's
	// reaction to that notification.
	public ValueTask<GetAccountSessionResponse> Handle(
		GetAccountSessionRequest request,
		CancellationToken cancellationToken)
	{
		var snapshot = _sessionService.Current;
		var account = snapshot.Account;
		var avatarVersion = _avatarCache.Version;

		return new ValueTask<GetAccountSessionResponse>(new GetAccountSessionResponse
		{
			Status = CamelCase(snapshot.Status.ToString()),
			Connectivity = CamelCase(snapshot.Connectivity.ToString()),
			Account = account is null
				? null
				: new AccountProfilePayload
				{
					Subject = account.Subject,
					DisplayName = account.DisplayName,
					AvatarAvailable = avatarVersion is not null,
					AvatarVersion = avatarVersion,
					CreatorUsername = account.CreatorUsername,
					Roles = account.Roles
				},
			OfflineSince = snapshot.OfflineSince,
			LastSuccessfulRefreshUtc = snapshot.LastSuccessfulRefreshUtc,
			Message = snapshot.Message,
			SignInFailure = snapshot.SignInFailure is { } failure ? CamelCase(failure.ToString()) : null,
			AccountManagementUrl = _endpoints.AccountManagementUrl
		});
	}

	private static string CamelCase(string value)
	{
		return JsonNamingPolicy.CamelCase.ConvertName(value);
	}
}
