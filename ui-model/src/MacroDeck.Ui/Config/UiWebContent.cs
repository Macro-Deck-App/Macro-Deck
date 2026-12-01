using MacroDeck.Ui.Dsl;

namespace MacroDeck.Ui.Config;

/// <summary>
/// A page the providing plugin serves from its own loopback listener, drawn in place as a sandboxed frame.
/// The element names only a <see cref="Path" />: the address is built from the listener the plugin reported
/// when its session opened, so it can never point at another computer or another origin.
///
/// <para>
/// <b>The frame is isolated.</b> It runs with scripts and forms allowed and nothing else: an opaque origin, no
/// access to the page around it, no referrer, and none of the Macro Deck UI's cookies or storage. The page can
/// still talk to its own plugin, for example over a WebSocket to the same listener. Serve the page with
/// <c>Content-Security-Policy: sandbox allow-scripts allow-forms</c> as well, so opening its address directly
/// gives the same isolation.
/// </para>
///
/// <para>
/// <b>Desktop only, and local only.</b> Only the Macro Deck desktop UI draws this element, and only when it
/// runs on the computer that runs Macro Deck, and inside the desktop app only on platforms where the frame has
/// been verified to be unable to reach the app. Everywhere else the reader draws the node's
/// <see cref="UiElement.Fallback" />, or a short explanation when there is none. A plugin whose session reported
/// no listener, and an in-process provider, get the explanation too. A reader that predates the type declines
/// it and draws the fallback, so give the element one where it matters.
/// </para>
/// </summary>
public sealed record UiWebContent : UiLeaf
{
	/// <summary>The smallest height a reader draws the frame at, in pixels.</summary>
	public const int MinHeight = 120;

	/// <summary>The largest height a reader draws the frame at, in pixels.</summary>
	public const int MaxHeight = 1200;

	/// <summary>The height a reader draws the frame at when <see cref="Height" /> is absent, in pixels.</summary>
	public const int DefaultHeight = 360;

	/// <summary>The path of the page on the plugin's own listener, starting with <c>/</c> and optionally carrying
	/// a query, such as <c>/settings?tab=device</c>. Never a full URL: a value with a scheme, a host or a leading
	/// <c>//</c> is not drawn.</summary>
	public UiValue<string> Path { get; init; }

	/// <summary>The frame's height in pixels. Absent draws <see cref="DefaultHeight" />; a reader clamps the value
	/// to <see cref="MinHeight" />..<see cref="MaxHeight" />. The frame always takes the available width.</summary>
	public UiValue<int> Height { get; init; }

	/// <summary>The frame's accessible name, such as the name of the page. Absent uses a generic one.</summary>
	public UiText Label { get; init; }

	/// <inheritdoc />
	public override string Type => UiConfigPrimitives.WebContent;

	/// <inheritdoc />
	protected internal override void DeclareProperties(UiPropertyDeclaration properties)
	{
		ArgumentNullException.ThrowIfNull(properties);

		base.DeclareProperties(properties);

		properties.Set(UiConfigProperties.Path, Path);
		properties.Set(UiConfigProperties.Height, Height);
		properties.Set(UiConfigProperties.Label, Label.Value);
	}
}
