using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Parameters;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal static class FileSystemParameters
{
	public const string PathName = "path";
	public const string SourceName = "source";
	public const string DestinationName = "destination";
	public const string ContentName = "content";
	public const string NewNameName = "newName";
	public const string OutputVariableName = "outputVariable";
	public const string IfExistsName = "ifExists";
	public const string DeleteModeName = "deleteMode";
	public const string FilterName = "filter";
	public const string RecursiveName = "recursive";

	public const string IfExistsFail = "fail";
	public const string IfExistsOverwrite = "overwrite";
	public const string IfExistsKeep = "keep";

	public const string DeleteToTrash = "trash";
	public const string DeletePermanently = "permanent";

	public static ActionParameter File(string name, LocalizedText label)
	{
		return ActionParameter.File(name, label, Strings.PathDescription(), required: true);
	}

	public static ActionParameter Folder(string name, LocalizedText label)
	{
		return ActionParameter.Folder(name, label, Strings.PathDescription(), true);
	}

	public static ActionParameter Destination()
	{
		return ActionParameter.Text(DestinationName,
			Strings.Destination(),
			Strings.DestinationDescription(),
			required: true);
	}

	public static ActionParameter Content()
	{
		return ActionParameter.MultilineText(ContentName, Strings.Content(), Strings.ContentDescription());
	}

	public static ActionParameter NewName()
	{
		return ActionParameter.Text(NewNameName, Strings.NewName(), Strings.NewNameDescription(), required: true);
	}

	public static ActionParameter OutputVariable(LocalizedText description)
	{
		return ActionParameter.Autocomplete(OutputVariableName,
			Strings.OutputVariable(),
			description,
			optionsSourceId: HostOptionsSources.UserVariables,
			required: true);
	}

	public static ActionParameter IfExists(LocalizedText description)
	{
		return ActionParameter.Choice(IfExistsName,
			[
				new ActionParameterOption { Value = IfExistsFail, Label = Strings.IfExistsFail() },
				new ActionParameterOption { Value = IfExistsOverwrite, Label = Strings.IfExistsOverwrite() },
				new ActionParameterOption { Value = IfExistsKeep, Label = Strings.IfExistsKeep() }
			],
			Strings.IfExists(),
			description,
			IfExistsFail,
			true);
	}

	public static ActionParameter DeleteMode()
	{
		return ActionParameter.Choice(DeleteModeName,
			[
				new ActionParameterOption { Value = DeleteToTrash, Label = Strings.DeleteModeTrash() },
				new ActionParameterOption { Value = DeletePermanently, Label = Strings.DeleteModePermanent() }
			],
			Strings.DeleteMode(),
			Strings.DeleteModeDescription(),
			DeleteToTrash,
			true);
	}

	public static ActionParameter Filter()
	{
		return ActionParameter.Text(FilterName,
			Strings.Filter(),
			Strings.FilterDescription(),
			defaultValue: NameFilter.MatchAll);
	}

	public static ActionParameter Recursive()
	{
		return ActionParameter.Toggle(RecursiveName, Strings.Recursive(), Strings.RecursiveDescription());
	}
}
