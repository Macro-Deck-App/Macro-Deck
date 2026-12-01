namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// Where one widget of a type the caller registered is placed, as
/// <see cref="IWidgetApi.GetWidgetDataAsync" /> reports it in <see cref="WidgetDataSnapshot.Placement" />.
/// Cells are counted from the top-left corner of the folder grid, starting at <c>0</c>.
///
/// <para>
/// A pinned widget reports the folder it is defined in, even where it is also shown in the folders below
/// it or across its profile; <see cref="IsPinned" /> says that it is pinned, not where it is shown. Which
/// clients show the widget, and in which folder each of them is, is not part of the placement.
/// </para>
/// </summary>
public sealed record WidgetGridPlacement
{
	/// <summary>The profile the widget's folder belongs to.</summary>
	public required string ProfileId { get; init; }

	/// <summary>The folder the widget is defined in.</summary>
	public required string FolderId { get; init; }

	/// <summary>The column of the widget's top-left cell.</summary>
	public required int Column { get; init; }

	/// <summary>The row of the widget's top-left cell.</summary>
	public required int Row { get; init; }

	/// <summary>How many columns the widget spans, at least <c>1</c>.</summary>
	public required int ColumnSpan { get; init; }

	/// <summary>How many rows the widget spans, at least <c>1</c>.</summary>
	public required int RowSpan { get; init; }

	/// <summary>
	/// The number of columns of the folder grid, resolved the way the deck lays the folder out: the
	/// folder's own size, else the nearest parent folder's, else the profile default. A widget left behind
	/// by a grid that later shrank can reach past it.
	/// </summary>
	public required int FolderColumns { get; init; }

	/// <summary>The number of rows of the folder grid, resolved like <see cref="FolderColumns" />.</summary>
	public required int FolderRows { get; init; }

	/// <summary>Whether the widget is pinned, so that it is also shown outside <see cref="FolderId" />.</summary>
	public bool IsPinned { get; init; }
}
