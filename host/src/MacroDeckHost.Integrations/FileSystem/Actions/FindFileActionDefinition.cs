using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class FindFileActionDefinition : FileSystemActionDefinition
{
	public const string WhichName = "which";
	public const string Newest = "newest";
	public const string Oldest = "oldest";

	public FindFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "find-file";

	public override LocalizedText Name => Strings.Actions.FindFile.Name();

	public override LocalizedText Description => Strings.Actions.FindFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder()),
		ActionParameter.Choice(WhichName,
			[
				new ActionParameterOption { Value = Newest, Label = Strings.Actions.FindFile.Newest() },
				new ActionParameterOption { Value = Oldest, Label = Strings.Actions.FindFile.Oldest() }
			],
			Strings.Actions.FindFile.Which(),
			Strings.Actions.FindFile.WhichDescription(),
			Newest,
			true),
		FileSystemParameters.Filter(),
		FileSystemParameters.Recursive(),
		FileSystemParameters.OutputVariable(Strings.Actions.FindFile.OutputVariableDescription())
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolder(Read(context, FileSystemParameters.PathName));
		var newest = ReadChoice(context, WhichName, Newest, Newest, Oldest) == Newest;
		var filter = NameFilter.Parse(Read(context, FileSystemParameters.FilterName));
		var recursive = ReadBool(context, FileSystemParameters.RecursiveName, false);
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		FileOperations.RequireFolder(path);

		var items = await Task.Run(() => TreeWalker.Search(path, recursive, context.CancellationToken),
				context.CancellationToken)
			.ConfigureAwait(false);
		var files = items.Where(item => !item.IsFolder && filter.Matches(item.Name)).ToList();
		if (files.Count == 0)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.NotFound, Strings.Errors.NoneFound(path));
		}

		var found = newest
			? files.MaxBy(item => item.LastWriteTimeUtc)
			: files.MinBy(item => item.LastWriteTimeUtc);
		return await WriteVariableAsync(context, variable, VariableType.Text, found.FullPath).ConfigureAwait(false);
	}
}
