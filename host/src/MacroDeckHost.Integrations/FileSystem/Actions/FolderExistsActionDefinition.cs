using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class FolderExistsActionDefinition : FileSystemActionDefinition
{
	public FolderExistsActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "folder-exists";

	public override LocalizedText Name => Strings.Actions.FolderExists.Name();

	public override LocalizedText Description => Strings.Actions.FolderExists.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.Folder(FileSystemParameters.PathName, Strings.Parameters.Folder()),
		FileSystemParameters.OutputVariable(Strings.Actions.FolderExists.OutputVariableDescription())
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFolder(Read(context, FileSystemParameters.PathName));
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		return WriteVariableAsync(context, variable, VariableType.Boolean, Directory.Exists(path));
	}
}
