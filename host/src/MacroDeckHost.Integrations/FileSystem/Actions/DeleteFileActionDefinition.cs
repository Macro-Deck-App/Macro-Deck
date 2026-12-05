using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class DeleteFileActionDefinition : FileSystemActionDefinition
{
	public DeleteFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "delete-file";

	public override LocalizedText Name => Strings.Actions.DeleteFile.Name();

	public override LocalizedText Description => Strings.Actions.DeleteFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.DeleteMode()
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.PathName));
		var mode = ReadChoice(context,
			FileSystemParameters.DeleteModeName,
			FileSystemParameters.DeleteToTrash,
			FileSystemParameters.DeleteToTrash,
			FileSystemParameters.DeletePermanently);
		using var own = Services.OwnChanges.Begin(path);
		await FileOperations.DeleteFileAsync(path, mode, Services.Trash, context.CancellationToken)
			.ConfigureAwait(false);
		return ActionResult.Success();
	}
}
