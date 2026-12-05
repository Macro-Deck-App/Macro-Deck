using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class RenameFolderActionDefinition : FileSystemActionDefinition
{
	public RenameFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "rename-folder";

	public override LocalizedText Name => Strings.Actions.RenameFolder.Name();

	public override LocalizedText Description => Strings.Actions.RenameFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder()),
		FileSystemParameters.NewName()
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.PathName));
		var name = FileSystemPaths.ValidateName(Read(context, FileSystemParameters.NewNameName));
		FileSystemPaths.EnsureNotProtected(path);
		var target = Path.Join(Path.GetDirectoryName(FileSystemPaths.Normalize(path)), name);
		using var own = Services.OwnChanges.Begin(path, target);
		FileOperations.MoveFolder(path, target, Services.MoveDirectory, context.CancellationToken);
		return ActionResult.SucceededTask;
	}
}
