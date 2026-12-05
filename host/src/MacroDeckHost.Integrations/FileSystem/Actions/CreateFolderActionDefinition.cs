using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class CreateFolderActionDefinition : FileSystemActionDefinition
{
	public CreateFolderActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "create-folder";

	public override LocalizedText Name => Strings.Actions.CreateFolder.Name();

	public override LocalizedText Description => Strings.Actions.CreateFolder.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder())
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolderToChange(Read(context, FileSystemParameters.PathName));
		if (File.Exists(path))
		{
			throw FileSystemErrors.AlreadyExists(path);
		}

		if (Directory.Exists(path))
		{
			return ActionResult.SucceededTask;
		}

		var topmost = path;
		while (Path.GetDirectoryName(topmost) is { Length: > 0 } parent && !Directory.Exists(parent))
		{
			topmost = parent;
		}

		using var own = Services.OwnChanges.Begin(topmost);
		Directory.CreateDirectory(path);
		return ActionResult.SucceededTask;
	}
}
