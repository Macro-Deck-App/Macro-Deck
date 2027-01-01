namespace MacroDeckHost.Mcp.Tools;

public static class McpEntityKinds
{
	public const string Profiles = "profiles";
	public const string Folders = "folders";
	public const string Widgets = "widgets";
	public const string Automations = "automations";
	public const string Scripts = "scripts";
	public const string Variables = "variables";
	public const string IconPacks = "iconPacks";
	public const string Icons = "icons";
	public const string Themes = "themes";

	public static readonly IReadOnlyList<string> All =
		[Profiles, Folders, Widgets, Automations, Scripts, Variables, IconPacks, Icons, Themes];

	public static string Normalize(string? entity)
	{
		var trimmed = entity?.Trim();
		return All.FirstOrDefault(kind => kind.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
			?? throw McpToolErrors.Create(McpToolErrors.InvalidArgument,
				$"entity must be one of: {string.Join(", ", All)}.");
	}
}
