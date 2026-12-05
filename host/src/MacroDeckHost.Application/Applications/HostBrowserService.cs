using MacroDeck.Sdk.Links;

namespace MacroDeckHost.Application.Applications;

public sealed class HostBrowserService(HostBrowserGrants grants, IExternalUrlOpener opener)
{
	public bool IsSupported => opener.IsSupported;

	public IHostBrowser ForIntegration(string integrationId)
	{
		ArgumentException.ThrowIfNullOrEmpty(integrationId);
		return new IntegrationHostBrowser(this, integrationId);
	}

	public HostBrowserOpenResult Open(string providerId, string url)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerId);

		if (!ExternalUrls.TryNormalizeWebUrl(url, out var normalized))
		{
			throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url));
		}

		if (!opener.IsSupported)
		{
			return HostBrowserOpenResult.Unsupported;
		}

		if (!grants.TryTake(providerId))
		{
			return HostBrowserOpenResult.OutsideInteraction;
		}

		var result = opener.Open(normalized);
		if (result.Success)
		{
			return HostBrowserOpenResult.Opened;
		}

		return result.Error switch
		{
			ExternalUrlOpenError.HostLocked => HostBrowserOpenResult.HostLocked,
			ExternalUrlOpenError.NotSupported => HostBrowserOpenResult.Unsupported,
			_ => throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url))
		};
	}

	private sealed class IntegrationHostBrowser(HostBrowserService owner, string integrationId) : IHostBrowser
	{
		public bool IsSupported => owner.IsSupported;

		public Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default)
		{
			ArgumentNullException.ThrowIfNull(url);
			if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
			{
				throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url));
			}

			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(owner.Open(integrationId, url.AbsoluteUri));
		}
	}
}
