using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed class PlatformAccessTokenHandler : DelegatingHandler
{
	public const string HeaderName = "x-staging-access-token";

	private readonly PlatformEnvironment _environment;

	public PlatformAccessTokenHandler(PlatformEnvironment environment)
	{
		_environment = environment;
	}

	protected override Task<HttpResponseMessage> SendAsync(
		HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		if (_environment.AccessToken is { } token
			&& request.RequestUri is { } uri
			&& _environment.Platform.BaseUrl.IsBaseOf(uri))
		{
			request.Headers.TryAddWithoutValidation(HeaderName, token);
		}

		return base.SendAsync(request, cancellationToken);
	}
}
