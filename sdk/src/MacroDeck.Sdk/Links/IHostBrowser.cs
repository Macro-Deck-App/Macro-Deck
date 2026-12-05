namespace MacroDeck.Sdk.Links;

/// <summary>
/// Opens a web page in the default browser of the computer Macro Deck runs on. Reached through
/// <c>IIntegrationContext.Browser</c>. To open a link on the phone or browser that raised a UI event instead,
/// use <c>IUiEventOrigin.OpenUrlAsync</c>.
///
/// <para>
/// A page opens only in answer to the user: within a few seconds after one of this integration's actions started
/// or after the user pressed or changed one of its UI elements, and only one page per such interaction. Macro
/// Deck also refuses while the computer is locked. A plugin may use it only when its manifest declares
/// <c>host:browser</c>; an integration built into Macro Deck always may.
/// </para>
/// </summary>
public interface IHostBrowser
{
	/// <summary>
	/// Whether this Macro Deck can open pages for this integration at all: the computer supports it and, for a
	/// plugin, the manifest declares <c>host:browser</c>. A plugin learns it when it registers; a Macro Deck that
	/// predates this capability reports <c>false</c>. <c>true</c> does not mean the next call succeeds, see
	/// <see cref="OpenAsync" />.
	/// </summary>
	bool IsSupported { get; }

	/// <summary>
	/// Opens <paramref name="url" /> in the computer's default browser. Never throws because the page could not be
	/// opened: every refusal is a <see cref="HostBrowserOpenResult" />.
	/// </summary>
	/// <returns><see cref="HostBrowserOpenResult.Opened" /> when the link was handed to the operating system, which
	/// does not prove a browser window appeared; otherwise why Macro Deck refused.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="url" /> is null.</exception>
	/// <exception cref="ArgumentException"><paramref name="url" /> is not an absolute <c>http</c> or <c>https</c>
	/// URL.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
	Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default);
}
