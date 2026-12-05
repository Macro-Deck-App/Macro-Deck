using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class RenameFileActionDefinition : FileSystemActionDefinition
{
	public RenameFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "rename-file";

	public override LocalizedText Name => Strings.Actions.RenameFile.Name();

	public override LocalizedText Description => Strings.Actions.RenameFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.NewName()
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.PathName));
		var name = FileSystemPaths.ValidateName(Read(context, FileSystemParameters.NewNameName));
		var target = Path.Join(Path.GetDirectoryName(path), name);
		using var own = Services.OwnChanges.Begin(path, target);
		FileOperations.MoveFile(path, target, FileSystemParameters.IfExistsFail);
		return ActionResult.SucceededTask;
	}
}
