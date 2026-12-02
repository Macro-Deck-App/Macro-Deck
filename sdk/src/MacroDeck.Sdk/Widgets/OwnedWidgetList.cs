namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// The stored widgets of the types the caller registered, as <see cref="IWidgetApi.GetOwnedWidgetsAsync" />
/// reads them at one moment. Widgets of other providers, built-in widgets and widgets in a virtual profile
/// are never listed.
/// </summary>
public sealed class OwnedWidgetList
{
	/// <summary>One entry per widget, in no guaranteed order.</summary>
	public required IReadOnlyList<OwnedWidget> Widgets { get; init; }

	/// <summary>
	/// Whether the list stopped at its size bound and leaves widgets out. A widget missing from a truncated
	/// list may still exist, so never treat its absence as a deletion.
	/// </summary>
	public bool IsTruncated { get; init; }
}

/// <summary>A widget of a type the caller registered.</summary>
public sealed class OwnedWidget
{
	/// <summary>The widget instance.</summary>
	public required string WidgetId { get; init; }

	/// <summary>The qualified widget type id, <c>&lt;owner&gt;::&lt;local id&gt;</c>.</summary>
	public required string WidgetTypeId { get; init; }
}
