using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Mcp;

public sealed record McpValidationContext(
	int Index,
	Guid TokenId,
	List<McpProblem> Problems,
	List<McpConfirmation> Confirmations,
	Dictionary<string, string> Declared,
	Dictionary<string, ThemeDocument> ThemeDrafts,
	IReadOnlySet<string> ProtectedVariables)
{
	public void Problem(string path, string code, string message)
	{
		Problems.Add(new McpProblem(Index, path, code, message));
	}

	public void Confirm(
		string kind,
		string detail,
		string? integrationId = null,
		string? actionId = null,
		string? name = null)
	{
		if (!Confirmations.Any(existing => existing.Kind == kind && existing.Detail == detail))
		{
			Confirmations.Add(new McpConfirmation(Index, kind, detail, integrationId, actionId, name));
		}
	}
}
