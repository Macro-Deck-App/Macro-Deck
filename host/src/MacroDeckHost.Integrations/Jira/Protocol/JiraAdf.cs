using System.Text.Json.Nodes;

namespace MacroDeckHost.Integrations.Jira.Protocol;

internal static class JiraAdf
{
	public static JsonObject FromText(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		var paragraphs = new JsonArray();
		var blocks = text.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Replace('\r', '\n')
			.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

		foreach (var block in blocks)
		{
			var lines = block.Trim('\n').Split('\n');
			var content = new JsonArray();
			for (var index = 0; index < lines.Length; index++)
			{
				if (index > 0)
				{
					content.Add(new JsonObject { ["type"] = "hardBreak" });
				}

				if (lines[index].Length > 0)
				{
					content.Add(new JsonObject { ["type"] = "text", ["text"] = lines[index] });
				}
			}

			if (content.Count > 0)
			{
				paragraphs.Add(new JsonObject { ["type"] = "paragraph", ["content"] = content });
			}
		}

		return new JsonObject { ["type"] = "doc", ["version"] = 1, ["content"] = paragraphs };
	}
}
