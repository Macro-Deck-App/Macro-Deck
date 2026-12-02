using System.Text.Json;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;

namespace MacroDeckHost.Application.Widgets;

public interface IWidgetDataReader
{
	WidgetDataSnapshot? Read(string ownerId, string widgetId);

	IReadOnlyList<OwnedWidget> ListOwned(string ownerId);
}

// The owner is the authenticated caller, never anything a request names, so a provider only ever reads
// widgets of the types it registered under its own id.
public sealed class WidgetDataReader : IWidgetDataReader
{
	private readonly IFolderCache _folders;
	private readonly IProfileCache _profiles;

	public WidgetDataReader(IFolderCache folders, IProfileCache profiles)
	{
		_folders = folders;
		_profiles = profiles;
	}

	public WidgetDataSnapshot? Read(string ownerId, string widgetId)
	{
		if (string.IsNullOrEmpty(ownerId) || !Guid.TryParse(widgetId, out var id))
		{
			return null;
		}

		var (folder, widget) = _folders.GetAllFolders()
			.SelectMany(candidate => candidate.Widgets.Select(entry => (Folder: candidate, Widget: entry)))
			.FirstOrDefault(entry => entry.Widget.Id == id);

		if (widget is null || !IsOwnedBy(widget, ownerId))
		{
			return null;
		}

		return new WidgetDataSnapshot(id.ToString(), widget.Type, Parse(widget.Data))
		{
			Placement = PlacementOf(folder, widget)
		};
	}

	public IReadOnlyList<OwnedWidget> ListOwned(string ownerId)
	{
		if (string.IsNullOrEmpty(ownerId))
		{
			return [];
		}

		return
		[
			.. _folders.GetAllFolders()
				.SelectMany(folder => folder.Widgets)
				.Where(widget => IsOwnedBy(widget, ownerId))
				.Select(widget => new OwnedWidget { WidgetId = widget.Id.ToString(), WidgetTypeId = widget.Type })
		];
	}

	private static bool IsOwnedBy(WidgetEntity widget, string ownerId)
	{
		return QualifiedId.TryParse(widget.Type, out var type)
			&& string.Equals(type.OwnerId, ownerId, StringComparison.Ordinal);
	}

	private WidgetGridPlacement PlacementOf(FolderEntity folder, WidgetEntity widget)
	{
		var profileFolders = _folders.GetFoldersByProfileId(folder.ProfileId);
		var profile = _profiles.GetById(folder.ProfileId);
		var columns = profile?.DefaultColumns ?? GridDefaults.Columns;
		var rows = profile?.DefaultRows ?? GridDefaults.Rows;
		return new WidgetGridPlacement
		{
			ProfileId = folder.ProfileId.ToString(),
			FolderId = folder.Id.ToString(),
			Column = widget.PositionX,
			Row = widget.PositionY,
			ColumnSpan = widget.Width,
			RowSpan = widget.Height,
			FolderColumns = GridInheritance.ResolveColumns(folder, profileFolders, columns),
			FolderRows = GridInheritance.ResolveRows(folder, profileFolders, rows),
			IsPinned = widget.IsPinned
		};
	}

	private static JsonElement Parse(string? json)
	{
		if (!string.IsNullOrWhiteSpace(json))
		{
			try
			{
				using var document = JsonDocument.Parse(json);
				if (document.RootElement.ValueKind == JsonValueKind.Object)
				{
					return document.RootElement.Clone();
				}
			}
			catch (JsonException)
			{
			}
		}

		using var empty = JsonDocument.Parse("{}");
		return empty.RootElement.Clone();
	}
}
