using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using MacroDeck.Plugin.Protocol.Limits;

namespace MacroDeckHost.Infrastructure.Rendering;

internal sealed record SvgSanitizeResult(XDocument? Document, string? Refusal);

internal static partial class SvgUiResourceSanitizer
{
	internal const int MaxDepth = 64;
	internal const int MaxReferenceDepth = 32;
	internal const long MaxExpandedNodes = 10_000;
	internal const long MaxFilterPrimitives = 256;
	internal const int MaxTurbulenceOctaves = 8;

	private static readonly XNamespace _svg = "http://www.w3.org/2000/svg";
	private static readonly XNamespace _xlink = "http://www.w3.org/1999/xlink";

	private static readonly HashSet<string> _forbiddenElements = new(StringComparer.OrdinalIgnoreCase)
	{
		"script",
		"foreignObject",
		"handler",
		"listener"
	};

	private static readonly HashSet<string> _animationElements = new(StringComparer.OrdinalIgnoreCase)
	{
		"animate",
		"set",
		"animateMotion",
		"animateTransform",
		"animateColor",
		"discard"
	};

	private static readonly HashSet<string> _vertexAttributes = new(StringComparer.Ordinal) { "d", "points" };

	[GeneratedRegex(@"url\s*\(\s*['""]?\s*([^)'""]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex UrlPattern();

	[GeneratedRegex(@"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?", RegexOptions.CultureInvariant)]
	private static partial Regex NumberPattern();

	public static SvgSanitizeResult Sanitize(ReadOnlyMemory<byte> svg)
	{
		if (svg.IsEmpty || svg.Length > ProtocolLimits.MaxUiResourceBytes)
		{
			return Refuse($"An SVG is 1 to {ProtocolLimits.MaxUiResourceBytes} bytes.");
		}

		XDocument document;
		try
		{
			if (CheckStructure(svg) is { } refusal)
			{
				return Refuse(refusal);
			}

			using var reader = XmlReader.Create(new MemoryStream(svg.ToArray(), false), ReaderSettings());
			document = XDocument.Load(reader);
		}
		catch (XmlException)
		{
			return Refuse("The SVG is not well-formed XML, or it uses an entity.");
		}

		var root = document.Root;
		if (root is null || root.Name != _svg + "svg")
		{
			return Refuse("The document is not an SVG: its root must be an svg element in the SVG namespace.");
		}

		var animations = root.Descendants()
			.Where(element => _animationElements.Contains(element.Name.LocalName))
			.ToList();

		foreach (var animation in animations)
		{
			animation.Remove();
		}

		foreach (var element in root.DescendantsAndSelf())
		{
			if (CheckElement(element) is { } refusal)
			{
				return Refuse(refusal);
			}
		}

		return CheckComplexity(root) is { } tooComplex
			? Refuse(tooComplex)
			: new SvgSanitizeResult(document, null);
	}

	// The depth limit is enforced while streaming so a deeply nested document never becomes a tree that
	// a later walk could overflow the stack on.
	private static string? CheckStructure(ReadOnlyMemory<byte> svg)
	{
		using var reader = XmlReader.Create(new MemoryStream(svg.ToArray(), false), ReaderSettings());

		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.ProcessingInstruction)
			{
				return "The SVG contains a processing instruction.";
			}

			if (reader.Depth > MaxDepth)
			{
				return $"The SVG nests elements more than {MaxDepth} levels deep.";
			}
		}

		return null;
	}

	// The document type declaration is skipped unread and nothing is resolved, so no entity is ever declared
	// and any entity reference other than the five XML ones fails the parse.
	private static XmlReaderSettings ReaderSettings()
	{
		return new XmlReaderSettings
		{
			DtdProcessing = DtdProcessing.Ignore,
			XmlResolver = null,
			IgnoreComments = true,
			IgnoreProcessingInstructions = false,
			CloseInput = true
		};
	}

	private static string? CheckElement(XElement element)
	{
		var name = element.Name.LocalName;

		if (_forbiddenElements.Contains(name))
		{
			return $"The SVG contains a {name} element.";
		}

		if (string.Equals(name, "style", StringComparison.OrdinalIgnoreCase)
			&& CheckCss(element.Value, true) is { } css)
		{
			return css;
		}

		if (string.Equals(name, "feTurbulence", StringComparison.Ordinal)
			&& element.Attribute("numOctaves") is { } octaves
			&& (!double.TryParse(octaves.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var count)
				|| count > MaxTurbulenceOctaves))
		{
			return $"The SVG asks for more than {MaxTurbulenceOctaves} turbulence octaves.";
		}

		foreach (var attribute in element.Attributes())
		{
			if (attribute.IsNamespaceDeclaration)
			{
				continue;
			}

			var local = attribute.Name.LocalName;

			if (local.StartsWith("on", StringComparison.OrdinalIgnoreCase))
			{
				return $"The SVG contains an event handler ({local}).";
			}

			if ((string.Equals(local, "href", StringComparison.OrdinalIgnoreCase)
					|| string.Equals(local, "src", StringComparison.OrdinalIgnoreCase))
				&& !attribute.Value.TrimStart().StartsWith('#'))
			{
				return "The SVG refers to something outside itself.";
			}

			var refuseEscapes = attribute.Name.Namespace == XNamespace.None
				|| attribute.Name.Namespace == _xlink
				|| string.Equals(local, "style", StringComparison.OrdinalIgnoreCase);
			if (CheckCss(attribute.Value, refuseEscapes) is { } refusal)
			{
				return refusal;
			}
		}

		return null;
	}

	// A CSS escape could spell url or @import past the checks below. Editor metadata in other namespaces may
	// hold Windows paths, but a style attribute is read as CSS whatever its namespace.
	private static string? CheckCss(string text, bool refuseEscapes)
	{
		if (refuseEscapes && text.Contains('\\'))
		{
			return "The SVG contains a backslash escape.";
		}

		if (text.Contains("@import", StringComparison.OrdinalIgnoreCase))
		{
			return "The SVG imports a style sheet.";
		}

		foreach (Match match in UrlPattern().Matches(text))
		{
			if (!match.Groups[1].Value.StartsWith('#'))
			{
				return "The SVG refers to something outside itself.";
			}
		}

		return null;
	}

	private static string? CheckComplexity(XElement root)
	{
		var ids = new Dictionary<string, XElement>(StringComparer.Ordinal);
		long vertices = 0;

		foreach (var element in root.DescendantsAndSelf())
		{
			if (element.Attribute("id")?.Value is { Length: > 0 } id)
			{
				ids.TryAdd(id, element);
			}

			vertices += Vertices(element);
		}

		var budget = new ComplexityBudget(ids, vertices);

		try
		{
			budget.Measure(root, 0);
		}
		catch (SvgTooComplexException exception)
		{
			return exception.Message;
		}

		return null;
	}

	private static long Vertices(XElement element)
	{
		long numbers = 0;
		foreach (var attribute in element.Attributes())
		{
			if (_vertexAttributes.Contains(attribute.Name.LocalName))
			{
				numbers += NumberPattern().Count(attribute.Value);
			}
		}

		return numbers / 2;
	}

	private static SvgSanitizeResult Refuse(string reason)
	{
		return new SvgSanitizeResult(null, reason);
	}

	private sealed class SvgTooComplexException(string message) : Exception(message);

	// Every reference draws its target again. A marker is drawn per vertex and inherits through groups and
	// style sheets, so it is charged for every vertex of the document.
	private sealed class ComplexityBudget(Dictionary<string, XElement> ids, long documentVertices)
	{
		private readonly Dictionary<XElement, (long Nodes, long Filters)> _measured = new();
		private readonly HashSet<XElement> _visiting = [];

		public (long Nodes, long Filters) Measure(XElement element, int referenceDepth)
		{
			if (_measured.TryGetValue(element, out var known))
			{
				return known;
			}

			if (!_visiting.Add(element))
			{
				throw new SvgTooComplexException("The SVG refers to itself in a loop.");
			}

			long nodes = 1;
			long filters = element.Name.LocalName.StartsWith("fe", StringComparison.Ordinal) ? 1 : 0;

			foreach (var child in element.Elements())
			{
				Add(Measure(child, referenceDepth), 1);
			}

			foreach (var target in References(element))
			{
				if (referenceDepth >= MaxReferenceDepth)
				{
					throw new SvgTooComplexException($"The SVG nests references more than {MaxReferenceDepth} deep.");
				}

				var times = string.Equals(target.Name.LocalName, "marker", StringComparison.Ordinal)
					? Math.Max(1, documentVertices)
					: 1;
				Add(Measure(target, referenceDepth + 1), times);
			}

			_visiting.Remove(element);
			_measured[element] = (nodes, filters);

			return (nodes, filters);

			void Add((long Nodes, long Filters) cost, long times)
			{
				nodes = Saturate(nodes, cost.Nodes, times);
				filters = Saturate(filters, cost.Filters, times);

				if (nodes > MaxExpandedNodes)
				{
					throw new SvgTooComplexException(
						$"The SVG expands to more than {MaxExpandedNodes} elements when drawn.");
				}

				if (filters > MaxFilterPrimitives)
				{
					throw new SvgTooComplexException(
						$"The SVG applies more than {MaxFilterPrimitives} filter primitives when drawn.");
				}
			}
		}

		private IEnumerable<XElement> References(XElement element)
		{
			var texts = element.Attributes()
				.Where(attribute => !attribute.IsNamespaceDeclaration)
				.Select(attribute => attribute.Value);

			if (string.Equals(element.Name.LocalName, "style", StringComparison.OrdinalIgnoreCase))
			{
				texts = texts.Append(element.Value);
			}

			foreach (var text in texts)
			{
				var trimmed = text.Trim();
				if (trimmed.StartsWith('#') && ids.TryGetValue(trimmed[1..], out var direct))
				{
					yield return direct;
				}

				foreach (Match match in UrlPattern().Matches(text))
				{
					if (ids.TryGetValue(match.Groups[1].Value.Trim().TrimStart('#'), out var target))
					{
						yield return target;
					}
				}
			}
		}

		private static long Saturate(long total, long cost, long times)
		{
			var added = cost > 0 && times > (MaxExpandedNodes + 1) / cost ? MaxExpandedNodes + 1 : cost * times;
			return Math.Min(total + added, long.MaxValue / 2);
		}
	}
}
