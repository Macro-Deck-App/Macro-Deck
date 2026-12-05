using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class ListFolderActionDefinition : FileSystemActionDefinition
{
	public const string KindName = "kind";
	public const string FormatName = "format";
	public const string CountVariableName = "countVariable";
	public const string Files = "files";
	public const string Folders = "folders";
	public const string Both = "both";
	public const string FullPaths = "fullPaths";
	public const string Names = "names";

	public ListFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "list-folder";

	public override LocalizedText Name => Strings.Actions.ListFolder.Name();

	public override LocalizedText Description => Strings.Actions.ListFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder()),
		FileSystemParameters.Filter(),
		FileSystemParameters.Recursive(),
		ActionParameter.Choice(KindName,
			[
				new ActionParameterOption { Value = Files, Label = Strings.Actions.ListFolder.KindFiles() },
				new ActionParameterOption { Value = Folders, Label = Strings.Actions.ListFolder.KindFolders() },
				new ActionParameterOption { Value = Both, Label = Strings.Actions.ListFolder.KindBoth() }
			],
			Strings.Actions.ListFolder.Kind(),
			default,
			Files,
			true),
		ActionParameter.Choice(FormatName,
			[
				new ActionParameterOption
				{
					Value = FullPaths, Label = Strings.Actions.ListFolder.FormatFullPaths()
				},
				new ActionParameterOption { Value = Names, Label = Strings.Actions.ListFolder.FormatNames() }
			],
			Strings.Actions.ListFolder.Format(),
			default,
			FullPaths,
			true),
		FileSystemParameters.OutputVariable(Strings.Actions.ListFolder.OutputVariableDescription()),
		ActionParameter.Autocomplete(CountVariableName,
			Strings.Actions.ListFolder.CountVariable(),
			Strings.Actions.ListFolder.CountVariableDescription(),
			optionsSourceId: HostOptionsSources.UserVariables)
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolder(Read(context, FileSystemParameters.PathName));
		var filter = NameFilter.Parse(Read(context, FileSystemParameters.FilterName));
		var recursive = ReadBool(context, FileSystemParameters.RecursiveName, false);
		var kind = ReadChoice(context, KindName, Files, Files, Folders, Both);
		var names = ReadChoice(context, FormatName, FullPaths, FullPaths, Names) == Names;
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		var countVariable = Read(context, CountVariableName)?.Trim();
		FileOperations.RequireFolder(path);

		var items = await Task.Run(() => TreeWalker.Search(path, recursive, context.CancellationToken),
				context.CancellationToken)
			.ConfigureAwait(false);
		var matches = items.Where(item => kind == Both || item.IsFolder == (kind == Folders))
			.Where(item => filter.Matches(item.Name))
			.Select(item => names ? item.Name : item.FullPath)
			.Order(StringComparer.Create(CultureInfo.InvariantCulture, true))
			.ToList();

		var listed = await WriteVariableAsync(context, variable, VariableType.Text, string.Join('\n', matches))
			.ConfigureAwait(false);
		if (listed.Status != ActionResultStatus.Succeeded || string.IsNullOrEmpty(countVariable))
		{
			return listed;
		}

		return await WriteVariableAsync(context, countVariable, VariableType.Numeric, (double)matches.Count)
			.ConfigureAwait(false);
	}
}
