using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class ReadFileActionDefinition : FileSystemActionDefinition
{
	public ReadFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "read-file";

	public override LocalizedText Name => Strings.Actions.ReadFile.Name();

	public override LocalizedText Description => Strings.Actions.ReadFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.OutputVariable(Strings.Actions.ReadFile.OutputVariableDescription())
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFile(Read(context, FileSystemParameters.PathName));
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		var text = await TextFileReader.ReadAsync(path, context.CancellationToken).ConfigureAwait(false);
		return await WriteVariableAsync(context, variable, VariableType.Text, text).ConfigureAwait(false);
	}
}
