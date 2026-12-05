using MacroDeck.Sdk.Links;

namespace MacroDeck.Plugin.Testing.Fakes;

/// <summary>
/// In-memory <see cref="IHostBrowser" /> that records the pages it opens. Supported by default and answers
/// <see cref="HostBrowserOpenResult.Opened" />, as Macro Deck does for a plugin that declares <c>host:browser</c>
/// while one of its actions or UI events is being handled. Set <see cref="IsSupported" /> to <c>false</c> or
/// <see cref="NextResult" /> to a refusal to test the other cases, in which nothing is recorded.
/// </summary>
public sealed class FakeHostBrowser : IHostBrowser
{
	private readonly Lock _gate = new();
	private readonly List<Uri> _opened = [];

	/// <inheritdoc />
	public bool IsSupported { get; set; } = true;

	/// <summary>What every <see cref="OpenAsync" /> answers while <see cref="IsSupported" /> is <c>true</c>.</summary>
	public HostBrowserOpenResult NextResult { get; set; } = HostBrowserOpenResult.Opened;

	/// <summary>Every page opened so far, oldest first.</summary>
	public IReadOnlyList<Uri> Opened
	{
		get
		{
			lock (_gate)
			{
				return [.. _opened];
			}
		}
	}

	/// <inheritdoc />
	public Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(url);
		if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
		{
			throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url));
		}

		cancellationToken.ThrowIfCancellationRequested();

		var result = IsSupported ? NextResult : HostBrowserOpenResult.Unsupported;
		if (result == HostBrowserOpenResult.Opened)
		{
			lock (_gate)
			{
				_opened.Add(url);
			}
		}

		return Task.FromResult(result);
	}
}
