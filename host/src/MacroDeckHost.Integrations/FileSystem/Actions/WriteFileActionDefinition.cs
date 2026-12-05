using System.Text;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class WriteFileActionDefinition : FileSystemActionDefinition
{
	public const string ModeName = "mode";
	public const string NewLineName = "newLine";
	public const string Replace = "replace";
	public const string Append = "append";

	public WriteFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "write-file";

	public override LocalizedText Name => Strings.Actions.WriteFile.Name();

	public override LocalizedText Description => Strings.Actions.WriteFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.Content(),
		ActionParameter.Choice(ModeName,
			[
				new ActionParameterOption { Value = Append, Label = Strings.Actions.WriteFile.ModeAppend() },
				new ActionParameterOption { Value = Replace, Label = Strings.Actions.WriteFile.ModeReplace() }
			],
			Strings.Actions.WriteFile.Mode(),
			Strings.Actions.WriteFile.ModeDescription(),
			Append,
			true),
		ActionParameter.Toggle(NewLineName,
				Strings.Actions.WriteFile.NewLine(),
				Strings.Actions.WriteFile.NewLineDescription(),
				true)
			.OnlyWhen(ModeName, Append)
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.PathName));
		var content = Read(context, FileSystemParameters.ContentName) ?? string.Empty;
		var append = ReadChoice(context, ModeName, Append, Replace, Append) == Append;
		if (append && ReadBool(context, NewLineName, true))
		{
			content += Environment.NewLine;
		}

		if (Directory.Exists(path))
		{
			throw FileSystemErrors.NotAFile(path);
		}

		FileOperations.RequireParent(path);
		using var own = Services.OwnChanges.Begin(path);
		var bytes = new UTF8Encoding(false).GetBytes(content);
		if (!append)
		{
			await SafeFileWriter.ReplaceAsync(path, bytes, Services.OwnChanges, context.CancellationToken)
				.ConfigureAwait(false);
			return ActionResult.Success();
		}

		await using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, true);
		await stream.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
		return ActionResult.Success();
	}
}
