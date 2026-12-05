using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class MoveFolderActionDefinition : FileSystemActionDefinition
{
	public MoveFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "move-folder";

	public override LocalizedText Name => Strings.Actions.MoveFolder.Name();

	public override LocalizedText Description => Strings.Actions.MoveFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.SourceName, Strings.Parameters.SourceFolder()),
		FileSystemParameters.Destination()
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var source = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.SourceName));
		var destination = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.DestinationName));
		var target = FileOperations.TargetFor(source, destination);
		using var own = Services.OwnChanges.Begin(source, target);
		FileOperations.MoveFolder(source, target, Services.MoveDirectory, context.CancellationToken);
		return ActionResult.SucceededTask;
	}
}
