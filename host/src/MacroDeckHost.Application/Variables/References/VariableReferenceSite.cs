namespace MacroDeckHost.Application.Variables.References;

public enum VariableReferenceKind
{
	Widget,
	Folder,
	Profile,
	Automation,
	Script,
	Variable,
	Appearance
}

public sealed record VariableReferenceSite(
	VariableReferenceKind Kind,
	Guid? Id,
	string? Name,
	Guid? ProfileId = null,
	Guid? FolderId = null,
	string? WidgetType = null,
	int? Column = null,
	int? Row = null);
