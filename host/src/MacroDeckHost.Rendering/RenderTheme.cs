using MacroDeckHost.Rendering.Dom;

namespace MacroDeckHost.Rendering;

public sealed record RenderTheme
{
	private readonly IReadOnlyDictionary<string, string> _overrides;

	private RenderTheme(bool light, string? accent, IReadOnlyDictionary<string, string> overrides)
	{
		IsLight = light;
		Accent = accent;
		_overrides = overrides;
	}

	public static RenderTheme Dark { get; } = new(false, null, new Dictionary<string, string>());

	public static RenderTheme Light { get; } = new(true, null, new Dictionary<string, string>());

	public bool IsLight { get; }

	public string? Accent { get; }

	public RenderTheme WithAccent(string hex)
	{
		return new RenderTheme(IsLight, hex, _overrides);
	}

	public RenderTheme WithTokens(IReadOnlyDictionary<string, string> tokens)
	{
		return new RenderTheme(IsLight, Accent, tokens);
	}

	internal IReadOnlyDictionary<string, string> Tokens()
	{
		var sheet = StyleSheet.Shared;
		var tokens = new Dictionary<string, string>(sheet.DarkTokens, StringComparer.Ordinal);
		if (IsLight)
		{
			foreach (var (name, value) in sheet.LightTokens)
			{
				tokens[name] = value;
			}
		}

		foreach (var (name, value) in _overrides)
		{
			tokens[name] = value;
		}

		if (Accent is { } accent)
		{
			tokens["--color-accent"] = accent;
		}

		return tokens;
	}
}
