using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class CopyFolderActionDefinition : FileSystemActionDefinition
{
	public const string MergeName = "merge";

	public CopyFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "copy-folder";

	public override LocalizedText Name => Strings.Actions.CopyFolder.Name();

	public override LocalizedText Description => Strings.Actions.CopyFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.SourceName, Strings.Parameters.SourceFolder()),
		FileSystemParameters.Destination(),
		ActionParameter.Toggle(MergeName,
			Strings.Actions.CopyFolder.Merge(),
			Strings.Actions.CopyFolder.MergeDescription()),
		FileSystemParameters.IfExists(Strings.Actions.CopyFolder.IfExistsDescription()).OnlyWhen(MergeName, "true")
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var source = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.SourceName));
		var destination = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.DestinationName));
		var ifExists = ReadChoice(context,
			FileSystemParameters.IfExistsName,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsOverwrite,
			FileSystemParameters.IfExistsKeep);
		var merge = ReadBool(context, MergeName, false);
		var target = FileOperations.TargetFor(source, destination);
		using var own = Services.OwnChanges.Begin(target);
		await Task.Run(() => FileOperations.CopyFolder(source, target, ifExists, merge, context.CancellationToken),
				context.CancellationToken)
			.ConfigureAwait(false);
		return ActionResult.Success();
	}
}
