using MacroDeckHost.Application.Paths;

namespace MacroDeckHost.Application.Mcp;

public static class McpDataDirectory
{
	public static string Of(IMacroDeckPaths paths)
	{
		return Path.Combine(paths.DataDirectory, "mcp");
	}
}
