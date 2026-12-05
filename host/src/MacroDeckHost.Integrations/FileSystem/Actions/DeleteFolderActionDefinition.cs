using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class DeleteFolderActionDefinition : FileSystemActionDefinition
{
	public const string IncludeContentsName = "includeContents";

	public DeleteFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "delete-folder";

	public override LocalizedText Name => Strings.Actions.DeleteFolder.Name();

	public override LocalizedText Description => Strings.Actions.DeleteFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder()),
		ActionParameter.Toggle(IncludeContentsName,
			Strings.Actions.DeleteFolder.IncludeContents(),
			Strings.Actions.DeleteFolder.IncludeContentsDescription()),
		FileSystemParameters.DeleteMode()
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.PathName));
		var includeContents = ReadBool(context, IncludeContentsName, false);
		var mode = ReadChoice(context,
			FileSystemParameters.DeleteModeName,
			FileSystemParameters.DeleteToTrash,
			FileSystemParameters.DeleteToTrash,
			FileSystemParameters.DeletePermanently);
		using var own = Services.OwnChanges.Begin(path);
		await FileOperations.DeleteFolderAsync(path, includeContents, mode, Services.Trash, context.CancellationToken)
			.ConfigureAwait(false);
		return ActionResult.Success();
	}
}
