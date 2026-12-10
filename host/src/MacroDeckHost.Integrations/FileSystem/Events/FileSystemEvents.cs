using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Localization;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Events;

namespace MacroDeckHost.Integrations.FileSystem.Events;

internal static class FileSystemEventIds
{
	public const string FileCreated = "file-created";
	public const string FileModified = "file-modified";
	public const string FileDeleted = "file-deleted";
	public const string FileRenamed = "file-renamed";
	public const string FolderChanged = "folder-changed";

	public static IReadOnlyList<string> All { get; } =
		[FileCreated, FileModified, FileDeleted, FileRenamed, FolderChanged];
}

internal static class FileSystemEventPayload
{
	public const string Folder = "folder";
	public const string Filter = "filter";
	public const string Recursive = "recursive";
	public const string Path = "path";
	public const string Name = "name";
	public const string IsFolder = "isFolder";
	public const string OldPath = "oldPath";
	public const string OldName = "oldName";
	public const string ChangeCount = "changeCount";
}

internal static class FileSystemEventDefinitions
{
	public static IReadOnlyList<EventDefinition> All { get; } =
	[
		Define(FileSystemEventIds.FileCreated,
			Strings.FileCreated.Name(),
			Strings.FileCreated.Description(),
			"plus",
			[Item(), ItemName(), IsFolder()]),
		Define(FileSystemEventIds.FileModified,
			Strings.FileModified.Name(),
			Strings.FileModified.Description(),
			"pencil",
			[Item(), ItemName()]),
		Define(FileSystemEventIds.FileDeleted,
			Strings.FileDeleted.Name(),
			Strings.FileDeleted.Description(),
			"trash",
			[Item(), ItemName()]),
		Define(FileSystemEventIds.FileRenamed,
			Strings.FileRenamed.Name(),
			Strings.FileRenamed.Description(),
			"file-text",
			[
				Item(),
				ItemName(),
				IsFolder(),
				ActionParameter.Text(FileSystemEventPayload.OldPath, Strings.OldPath()),
				ActionParameter.Text(FileSystemEventPayload.OldName, Strings.OldName())
			]),
		Define(FileSystemEventIds.FolderChanged,
			Strings.FolderChanged.Name(),
			Strings.FolderChanged.Description(),
			"folder",
			[ActionParameter.Number(FileSystemEventPayload.ChangeCount, Strings.ChangeCount())])
	];

	private static EventDefinition Define(
		string id,
		LocalizedText name,
		LocalizedText description,
		string icon,
		IReadOnlyList<ActionParameter> payload)
	{
		return new EventDefinition
		{
			Id = id,
			Name = name,
			Description = description,
			Category = AppStrings.Integrations.FileSystem.Name(),
			IconName = icon,
			ConfigurationParameters = [FolderParameter(), FilterParameter(), RecursiveParameter()],
			PayloadParameters = [FolderParameter(), FilterParameter(), RecursiveParameter(), .. payload]
		};
	}

	private static ActionParameter FolderParameter()
	{
		return new ActionParameter
		{
			Name = FileSystemEventPayload.Folder,
			Type = ActionParameterType.Folder,
			Label = Strings.Folder(),
			Description = Strings.FolderDescription(),
			Required = true,
			LiteralOnly = true
		};
	}

	private static ActionParameter FilterParameter()
	{
		return new ActionParameter
		{
			Name = FileSystemEventPayload.Filter,
			Type = ActionParameterType.String,
			Label = AppStrings.Integrations.FileSystem.Parameters.Filter(),
			Description = AppStrings.Integrations.FileSystem.Parameters.FilterDescription(),
			DefaultValue = NameFilter.MatchAll,
			Required = true,
			LiteralOnly = true,
			TextFilterOperators = false
		};
	}

	private static ActionParameter RecursiveParameter()
	{
		return new ActionParameter
		{
			Name = FileSystemEventPayload.Recursive,
			Type = ActionParameterType.Boolean,
			Label = AppStrings.Integrations.FileSystem.Parameters.Recursive(),
			Description = Strings.RecursiveDescription(),
			DefaultValue = false,
			Required = true,
			LiteralOnly = true
		};
	}

	private static ActionParameter Item()
	{
		return ActionParameter.Text(FileSystemEventPayload.Path, Strings.Path());
	}

	private static ActionParameter ItemName()
	{
		return ActionParameter.Text(FileSystemEventPayload.Name, Strings.ItemName());
	}

	private static ActionParameter IsFolder()
	{
		return ActionParameter.Toggle(FileSystemEventPayload.IsFolder, Strings.IsFolder());
	}
}
