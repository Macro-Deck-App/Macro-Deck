using System.Text.RegularExpressions;

namespace MacroDeckHost.Application.Store.Model;

public static partial class StorePackageIds
{
	private const int MaxLength = 128;

	public static bool IsValid(string? id)
	{
		return id is { Length: <= MaxLength } && PatternRegex().IsMatch(id);
	}

	[GeneratedRegex(@"^[a-z][a-z0-9]*(-[a-z0-9]+)*(\.[a-z][a-z0-9]*(-[a-z0-9]+)*)+\z")]
	private static partial Regex PatternRegex();
}
