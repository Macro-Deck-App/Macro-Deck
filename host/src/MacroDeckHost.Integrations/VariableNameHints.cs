using System.Globalization;
using System.Text;

namespace MacroDeckHost.Integrations;

internal static class VariableNameHints
{
	private static readonly Dictionary<char, string> _transliterations = new()
	{
		['а'] = "a",
		['б'] = "b",
		['в'] = "v",
		['г'] = "g",
		['ґ'] = "g",
		['д'] = "d",
		['е'] = "e",
		['ё'] = "e",
		['є'] = "ye",
		['ж'] = "zh",
		['з'] = "z",
		['и'] = "i",
		['і'] = "i",
		['ї'] = "yi",
		['й'] = "y",
		['к'] = "k",
		['л'] = "l",
		['м'] = "m",
		['н'] = "n",
		['о'] = "o",
		['п'] = "p",
		['р'] = "r",
		['с'] = "s",
		['т'] = "t",
		['у'] = "u",
		['ў'] = "u",
		['ф'] = "f",
		['х'] = "kh",
		['ц'] = "ts",
		['ч'] = "ch",
		['ш'] = "sh",
		['щ'] = "shch",
		['ъ'] = "",
		['ы'] = "y",
		['ь'] = "",
		['э'] = "e",
		['ю'] = "yu",
		['я'] = "ya",
		['α'] = "a",
		['β'] = "v",
		['γ'] = "g",
		['δ'] = "d",
		['ε'] = "e",
		['ζ'] = "z",
		['η'] = "i",
		['θ'] = "th",
		['ι'] = "i",
		['κ'] = "k",
		['λ'] = "l",
		['μ'] = "m",
		['ν'] = "n",
		['ξ'] = "x",
		['ο'] = "o",
		['π'] = "p",
		['ρ'] = "r",
		['σ'] = "s",
		['ς'] = "s",
		['τ'] = "t",
		['υ'] = "y",
		['φ'] = "f",
		['χ'] = "ch",
		['ψ'] = "ps",
		['ω'] = "o"
	};

	public static string Sanitize(string value)
	{
		var builder = new StringBuilder(value.Length);
		var lossy = false;
		foreach (var rune in value.ToLowerInvariant().EnumerateRunes())
		{
			if (rune.IsAscii)
			{
				var character = (char)rune.Value;
				builder.Append(char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) ? character : '_');
				continue;
			}

			if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}

			if (Transliterate(rune) is { } latin)
			{
				builder.Append(latin);
				continue;
			}

			builder.Append('_');
			lossy |= !Rune.IsWhiteSpace(rune) && !Rune.IsPunctuation(rune);
		}

		if (lossy)
		{
			builder.Append('_').Append(Hash(value));
		}

		return builder.ToString();
	}

	private static string? Transliterate(Rune rune)
	{
		if (rune.IsBmp && _transliterations.TryGetValue((char)rune.Value, out var direct))
		{
			return direct;
		}

		var text = rune.ToString();
		var decomposed = text.Normalize(NormalizationForm.FormD);
		if (string.Equals(decomposed, text, StringComparison.Ordinal))
		{
			return null;
		}

		var builder = new StringBuilder();
		foreach (var part in decomposed.EnumerateRunes())
		{
			if (Rune.GetUnicodeCategory(part) == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}

			if (part.IsAscii && (char.IsAsciiLetterLower((char)part.Value) || char.IsAsciiDigit((char)part.Value)))
			{
				builder.Append((char)part.Value);
			}
			else if (part.IsBmp && _transliterations.TryGetValue((char)part.Value, out var latin))
			{
				builder.Append(latin);
			}
			else
			{
				return null;
			}
		}

		return builder.ToString();
	}

	// FNV-1a over the original text, not string.GetHashCode: the hint must be the same on every run.
	private static string Hash(string value)
	{
		var hash = 2166136261u;
		foreach (var character in value)
		{
			hash = (hash ^ character) * 16777619u;
		}

		return hash.ToString("x8", CultureInfo.InvariantCulture);
	}
}
