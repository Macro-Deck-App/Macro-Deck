using System.Text;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class CreateFileActionDefinition : FileSystemActionDefinition
{
	public CreateFileActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "create-file";

	public override LocalizedText Name => Strings.Actions.CreateFile.Name();

	public override LocalizedText Description => Strings.Actions.CreateFile.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		FileSystemParameters.Content(),
		FileSystemParameters.IfExists(Strings.Actions.CreateFile.IfExistsDescription())
	];

	protected override async Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFileToChange(Read(context, FileSystemParameters.PathName));
		var content = Read(context, FileSystemParameters.ContentName) ?? string.Empty;
		var ifExists = ReadChoice(context,
			FileSystemParameters.IfExistsName,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsFail,
			FileSystemParameters.IfExistsOverwrite,
			FileSystemParameters.IfExistsKeep);

		if (Directory.Exists(path))
		{
			throw FileSystemErrors.NotAFile(path);
		}

		FileOperations.RequireParent(path);
		var bytes = new UTF8Encoding(false).GetBytes(content);
		using var own = Services.OwnChanges.Begin(path);
		if (File.Exists(path) || PathIdentity.IsLink(path))
		{
			if (ifExists == FileSystemParameters.IfExistsKeep)
			{
				return ActionResult.Success();
			}

			if (ifExists != FileSystemParameters.IfExistsOverwrite)
			{
				throw FileSystemErrors.AlreadyExists(path);
			}

			await SafeFileWriter.ReplaceAsync(path, bytes, Services.OwnChanges, context.CancellationToken)
				.ConfigureAwait(false);
			return ActionResult.Success();
		}

		await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 4096, true);
		await stream.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
		return ActionResult.Success();
	}
}
