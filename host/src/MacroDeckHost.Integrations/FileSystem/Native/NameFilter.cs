using System.IO.Enumeration;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal sealed class NameFilter
{
	public const string MatchAll = "*";

	private readonly string[] _patterns;
	private readonly bool _ignoreCase;

	private NameFilter(string[] patterns)
	{
		_patterns = patterns;
		_ignoreCase = FileSystemPaths.Comparison == StringComparison.OrdinalIgnoreCase;
	}

	public static NameFilter All { get; } = new([MatchAll]);

	public static NameFilter Parse(string? raw)
	{
		var patterns = (raw ?? string.Empty).Split(';',
			StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return patterns.Length == 0 ? All : new NameFilter(patterns);
	}

	public bool Matches(string name)
	{
		foreach (var pattern in _patterns)
		{
			if (FileSystemName.MatchesSimpleExpression(pattern, name, _ignoreCase))
			{
				return true;
			}
		}

		return false;
	}
}
