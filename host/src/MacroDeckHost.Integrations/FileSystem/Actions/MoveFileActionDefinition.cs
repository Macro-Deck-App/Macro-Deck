using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class MoveFileActionDefinition : FileSystemActionDefinition
{
	public MoveFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "move-file";

	public override LocalizedText Name => Strings.Actions.MoveFile.Name();

	public override LocalizedText Description => Strings.Actions.MoveFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.SourceName, Strings.Parameters.Source()),
		FileSystemParameters.Destination(),
		FileSystemParameters.IfExists(Strings.Parameters.IfExistsTargetDescription())
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var source = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.SourceName));
		var destination = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.DestinationName));
		var ifExists = ReadChoice(context,
			FileSystemParameters.IfExistsName,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsOverwrite,
			FileSystemParameters.IfExistsKeep);
		var target = FileOperations.TargetFor(source, destination);
		using var own = Services.OwnChanges.Begin(source, target);
		FileOperations.MoveFile(source, target, ifExists);
		return ActionResult.SucceededTask;
	}
}
