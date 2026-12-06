using System.Text.Json;
using MacroDeckHost.Application.Integrations.ConfigFlow;
using MacroDeckHost.Application.Secrets.Approvals;
using MacroDeckHost.Application.Variables.References;

namespace MacroDeckHost.Application.Mcp;

public sealed record McpBlockReferences(IReadOnlySet<string> Variables, IReadOnlySet<string> EventParameters);

public static class McpTemplateReferences
{
	public static McpBlockReferences OfNonSecretParameters(FlowBlockContent block)
	{
		var variables = new HashSet<string>(StringComparer.Ordinal);
		var events = new HashSet<string>(StringComparer.Ordinal);
		foreach (var parameter in block.Parameters)
		{
			if (parameter.Value.ValueKind == JsonValueKind.Object && SecretReferenceJson.TryGet(parameter.Value, out _))
			{
				continue;
			}

			TemplateReferenceCollector.Collect(parameter.Value, variables, events);
		}

		return new McpBlockReferences(variables, events);
	}
}
