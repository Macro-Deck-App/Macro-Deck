using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class FileInfoActionDefinition : FileSystemActionDefinition
{
	public const string PropertyName = "property";
	public const string Size = "size";
	public const string Modified = "modified";
	public const string Created = "created";
	public const string FileName = "name";
	public const string NameWithoutExtension = "nameWithoutExtension";
	public const string Extension = "extension";
	public const string Folder = "folder";
	public const string FullPath = "fullPath";

	private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";

	public FileInfoActionDefinition(FileSystemActionServices services)
		: base(services)
	{
	}

	public override string Id => "file-info";

	public override LocalizedText Name => Strings.Actions.FileInfo.Name();

	public override LocalizedText Description => Strings.Actions.FileInfo.Description();

	public override IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		FileSystemParameters.File(FileSystemParameters.PathName, Strings.Parameters.File()),
		ActionParameter.Choice(PropertyName,
			[
				new ActionParameterOption { Value = Size, Label = Strings.Actions.FileInfo.Size() },
				new ActionParameterOption { Value = Modified, Label = Strings.Actions.FileInfo.Modified() },
				new ActionParameterOption { Value = Created, Label = Strings.Actions.FileInfo.Created() },
				new ActionParameterOption { Value = FileName, Label = Strings.Actions.FileInfo.FileName() },
				new ActionParameterOption
				{
					Value = NameWithoutExtension, Label = Strings.Actions.FileInfo.NameWithoutExtension()
				},
				new ActionParameterOption { Value = Extension, Label = Strings.Actions.FileInfo.Extension() },
				new ActionParameterOption { Value = Folder, Label = Strings.Actions.FileInfo.Folder() },
				new ActionParameterOption { Value = FullPath, Label = Strings.Actions.FileInfo.FullPath() }
			],
			Strings.Actions.FileInfo.Property(),
			Strings.Actions.FileInfo.PropertyDescription(),
			Size,
			true),
		FileSystemParameters.OutputVariable(Strings.Actions.FileInfo.OutputVariableDescription())
	];

	protected override Task<ActionResult> RunAsync(ActionExecutionContext context)
	{
		var path = FileSystemPaths.ResolveFile(Read(context, FileSystemParameters.PathName));
		var property = ReadChoice(context,
			PropertyName,
			Size,
			Size,
			Modified,
			Created,
			FileName,
			NameWithoutExtension,
			Extension,
			Folder,
			FullPath);
		var variable = RequireVariable(context, FileSystemParameters.OutputVariableName);
		FileOperations.RequireFile(path);
		var info = new FileInfo(path);
		if (property == Size)
		{
			return WriteVariableAsync(context, variable, VariableType.Numeric, (double)info.Length);
		}

		var text = property switch
		{
			Modified => info.LastWriteTime.ToString(DateFormat, CultureInfo.InvariantCulture),
			Created => info.CreationTime.ToString(DateFormat, CultureInfo.InvariantCulture),
			FileName => info.Name,
			NameWithoutExtension => Path.GetFileNameWithoutExtension(info.Name),
			Extension => info.Extension.TrimStart('.'),
			Folder => info.DirectoryName ?? string.Empty,
			_ => info.FullName
		};
		return WriteVariableAsync(context, variable, VariableType.Text, text);
	}
}
