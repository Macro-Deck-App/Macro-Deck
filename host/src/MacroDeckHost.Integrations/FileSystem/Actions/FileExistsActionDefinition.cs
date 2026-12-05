using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class FileExistsActionDefinition : FileSystemActionDefinition
{
	public FileExistsActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "file-exists";

	public override LocalizedText Name => Strings.Actions.FileExists.Name();

	public override LocalizedText Description => Strings.Actions.FileExists.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.OutputVariable(Strings.Actions.FileExists.OutputVariableDescription())
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFile(Read(context, FileSystemParameters.PathName));
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		return WriteVariableAsync(context, variable, VariableType.Boolean, File.Exists(path));
	}
}
