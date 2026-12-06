namespace MacroDeckHost.Application.Ui.Transport.Messages.Variables;

public class GetVariableReferencesResponse
{
	public bool Success { get; set; }
	public List<VariableUsage> References { get; set; } = [];
	public TransportError? Error { get; set; }
}

public class VariableUsage
{
	public string Kind { get; set; } = string.Empty;
	public string? Id { get; set; }
	public string? Name { get; set; }
	public string? WidgetType { get; set; }
	public int? Column { get; set; }
	public int? Row { get; set; }
	public string? ProfileId { get; set; }
	public string? ProfileName { get; set; }
	public string? FolderId { get; set; }
	public string? FolderName { get; set; }
}
