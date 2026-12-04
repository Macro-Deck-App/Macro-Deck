using MacroDeck.Sdk.Ui;

namespace MacroDeck.Sdk.Links;

/// <summary>
/// The <see cref="IHostBrowser" /> of a context that cannot open pages: <see cref="IsSupported" /> is <c>false</c>
/// and <see cref="OpenAsync" /> answers <see cref="HostBrowserOpenResult.Unsupported" />.
/// </summary>
public sealed class UnsupportedHostBrowser : IHostBrowser
{
	public static readonly UnsupportedHostBrowser Instance = new();

	private UnsupportedHostBrowser()
	{
	}

	public bool IsSupported => false;

	public Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default)
	{
		UiEventOriginUrls.EnsureWebUrl(url);
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(HostBrowserOpenResult.Unsupported);
	}
}
