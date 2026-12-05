using MacroDeck.Localization;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.State;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Variables;

namespace MacroDeckHost.Integrations.FileSystem.Variables;

internal enum FolderVariableKind
{
	SizeGb,
	Files
}

internal static class FileSystemVariables
{
	public const string LastAction = "file_system_last_action";
	public const string LastPath = "file_system_last_path";
	public const string LastResult = "file_system_last_result";
	public const string LastError = "file_system_last_error";
	public const string LastEvent = "file_system_last_event";
	public const string LastEventPath = "file_system_last_event_path";
	public const string LastEventName = "file_system_last_event_name";
	public const string LastEventOldPath = "file_system_last_event_old_path";
	public const string LastEventTime = "file_system_last_event_time";

	public const double BytesPerGigabyte = 1_000_000_000d;

	private const string FolderPrefix = "file_system_folder_";
	private const string SizeSuffix = "_size_gb";
	private const string FilesSuffix = "_files";

	private static readonly TimeSpan _refresh = TimeSpan.FromSeconds(30);

	public static IReadOnlyList<VariableDefinition> LastActionVariables { get; } =
	[
		Define(LastAction, VariableType.Text, Strings.LastAction()),
		Define(LastPath, VariableType.Text, Strings.LastPath()),
		Define(LastResult, VariableType.Text, Strings.LastResult()),
		Define(LastError, VariableType.Text, Strings.LastError())
	];

	public static IReadOnlyList<VariableDefinition> LastEventVariables { get; } =
	[
		Define(LastEvent, VariableType.Text, Strings.LastEvent()),
		Define(LastEventPath, VariableType.Text, Strings.LastEventPath()),
		Define(LastEventName, VariableType.Text, Strings.LastEventName()),
		Define(LastEventOldPath, VariableType.Text, Strings.LastEventOldPath()),
		Define(LastEventTime, VariableType.Text, Strings.LastEventTime())
	];

	public static IReadOnlyList<VariableDefinition> Status { get; } = [.. LastActionVariables, .. LastEventVariables];

	public static IReadOnlyList<string> LastActionIds { get; } = Ids(LastActionVariables);

	public static IReadOnlyList<string> LastEventIds { get; } = Ids(LastEventVariables);

	public static IReadOnlyList<VariableDefinition> Templates { get; } =
		Folder(VariableNameTemplate.Placeholder("folder"), VariableNameTemplate.Placeholder("folder"));

	public static string Name(string slug, FolderVariableKind kind)
	{
		return FolderPrefix + slug + (kind == FolderVariableKind.SizeGb ? SizeSuffix : FilesSuffix);
	}

	public static IReadOnlyList<VariableDefinition> ForFolder(MonitoredFolder folder)
	{
		return Folder(folder.Slug, folder.Name);
	}

	public static IReadOnlyList<string> IdsOf(MonitoredFolder folder)
	{
		return Ids(ForFolder(folder));
	}

	public static bool TryParseFolder(string name, out string slug, out FolderVariableKind kind)
	{
		slug = string.Empty;
		kind = FolderVariableKind.SizeGb;
		if (!name.StartsWith(FolderPrefix, StringComparison.Ordinal))
		{
			return false;
		}

		var rest = name[FolderPrefix.Length..];
		if (rest.EndsWith(SizeSuffix, StringComparison.Ordinal) && rest.Length > SizeSuffix.Length)
		{
			slug = rest[..^SizeSuffix.Length];
			kind = FolderVariableKind.SizeGb;
			return true;
		}

		if (rest.EndsWith(FilesSuffix, StringComparison.Ordinal) && rest.Length > FilesSuffix.Length)
		{
			slug = rest[..^FilesSuffix.Length];
			kind = FolderVariableKind.Files;
			return true;
		}

		return false;
	}

	private static VariableDefinition[] Folder(string slug, string displayName)
	{
		return
		[
			VariableDefinition.Eager(Name(slug, FolderVariableKind.SizeGb), VariableType.Numeric, 2, _refresh) with
			{
				DisplayName = Strings.FolderSize(displayName), Unit = "GB"
			},
			VariableDefinition.Eager(Name(slug, FolderVariableKind.Files), VariableType.Numeric, 0, _refresh) with
			{
				DisplayName = Strings.FolderFiles(displayName)
			}
		];
	}

	private static VariableDefinition Define(string name, VariableType type, LocalizedString label)
	{
		return VariableDefinition.Eager(name, type, null, _refresh) with { DisplayName = label };
	}

	private static string[] Ids(IEnumerable<VariableDefinition> definitions)
	{
		return [.. definitions.Select(definition => definition.ResolvedId).OfType<string>()];
	}
}
