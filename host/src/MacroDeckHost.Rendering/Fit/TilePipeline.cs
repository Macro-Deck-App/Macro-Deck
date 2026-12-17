using System.Text.Json;
using MacroDeckHost.Rendering.Nodes;
using MacroDeckHost.Rendering.Dom;
using MacroDeckHost.Rendering.Layout;
using MacroDeckHost.Rendering.Text;
using MacroDeckHost.Rendering.Tree;

namespace MacroDeckHost.Rendering.Fit;

internal sealed class TilePipeline
{
	private const int FitPasses = 2;

	private const double FitEpsilon = 0.05;

	private const int FitSteps = 3;

	private const int NudgeSteps = 4;

	private const double NudgeFactor = 0.995;

	private const double FitTolerance = 0.5;

	private const double TextWidthTolerance = 0.01;

	private const double DescenderEm = 0.4;

	private readonly StyleResolver _styles;

	private readonly LayoutEngine _layout;

	private TilePipeline(TileRenderInput input, TextShaper shaper, IReadOnlyDictionary<string, int>? versionCaps)
	{
		Input = input;
		Shaper = shaper;
		Host = new RenderHost(input, versionCaps);
		_styles = new StyleResolver(StyleSheet.Shared,
			input.Theme.Tokens(),
			style => shaper.ZeroWidth(InlineLayout.FontOf(style)));
		_layout = new LayoutEngine(new InlineLayout(shaper));
		Document = new Element("html");
		Document.SetStyle("--font-sans", "MacroDeckSans");
		var body = new Element("body");
		Document.Append(body);
		Tile = new Element("div");
		Tile.SetStyle("position", "relative");
		Tile.SetStyle("overflow", "hidden");
		Tile.SetStyle("box-sizing", "border-box");
		Tile.SetStyle("background", input.TransparentTile ? "transparent" : "var(--color-bg-secondary)");
		Tile.SetStyle("color", "var(--color-text-primary)");
		Tile.SetStyle("width", NodeScope.Px(input.Width));
		Tile.SetStyle("height", NodeScope.Px(input.Height));
		body.Append(Tile);
		Surface = new Element("div");
		Surface.SetStyle("width", NodeScope.Px(input.Width));
		Surface.SetStyle("height", NodeScope.Px(input.Height));
		Surface.SetAttribute("dir", "ltr");
		Tile.Append(Surface);
	}

	public TileRenderInput Input { get; }

	public TextShaper Shaper { get; }

	public RenderHost Host { get; }

	public Element Document { get; }

	public Element Tile { get; }

	public Element Surface { get; }

	public UiNode? Root { get; private set; }

	public TreeBuilder? Builder { get; private set; }

	public LayoutEngine Engine => _layout;

	public static TilePipeline Run(TileRenderInput input, IRenderFonts fonts)
	{
		var pipeline = new TilePipeline(input, new TextShaper(fonts, input.Culture), null);
		pipeline.Build();
		pipeline.Measure();
		return pipeline;
	}

	public static TilePipeline Resolve(
		TileRenderInput input,
		IRenderFonts fonts,
		IReadOnlyDictionary<string, int>? versionCaps)
	{
		var pipeline = new TilePipeline(input, new TextShaper(fonts, input.Culture), versionCaps);
		pipeline.Build();
		return pipeline;
	}

	private void Build()
	{
		if (Input.Tree is { ValueKind: JsonValueKind.Object } tree && tree.TryGetProperty("root", out var rootValue))
		{
			Root = UiNode.Parse(rootValue);
		}

		if (Root is not null)
		{
			Builder = new TreeBuilder(Host);
			Builder.RenderRoot(Surface, Root, new BoxSize(Input.Width, Input.Height), Input.Basis);
		}

		Relayout();
		RoundContentSizedButtons();
	}

	private void Measure()
	{
		RelayoutLists();
		SettleFits();
		ChooseFirstFits();
		ScrollAnchoredLists();
		RoundContentSizedButtons();
	}

	private void RoundContentSizedButtons()
	{
		if (Host.ContentSizedButtons.Count == 0)
		{
			return;
		}

		foreach (var button in Host.ContentSizedButtons)
		{
			StackComponents.RoundToLaidOutHeight(button);
		}

		_styles.ResolveTree(Document);
	}

	public void Relayout()
	{
		_styles.ResolveTree(Document);
		var width = LayoutUnit.FromDouble(Input.Width);
		_layout.Layout(Document,
			new Constraint(width,
				width,
				LayoutUnit.FromDouble(Input.Height),
				width,
				LayoutUnit.FromDouble(Input.Height),
				false));
	}

	private void RelayoutLists()
	{
		var changed = false;
		foreach (var list in Host.Lists.ToList())
		{
			var horizontal = list.Classes.Contains("widget-list-horizontal");
			var (x, y) = Geometry.LayoutOffset(list);
			var client = horizontal
				? LayoutUnit.SnapSizeToPixel(list.Box.Height - list.Box.ScrollbarBottom, y)
				: LayoutUnit.SnapSizeToPixel(list.Box.Width - list.Box.ScrollbarRight, x);
			changed |= ListComponent.Relayout(list, client);
		}

		if (changed)
		{
			Relayout();
		}
	}

	private void ScrollAnchoredLists()
	{
		foreach (var list in Host.AnchoredLists)
		{
			var client = list.Box.Height - list.Box.ScrollbarBottom;
			list.Box.ScrollTop = Math.Max(0, (list.Box.ScrollableHeight - client).Value);
		}
	}

	// text-fit.ts runSettle: every fit back at its declared size, all measured, then all applied.
	private void SettleFits()
	{
		var fits = Host.Fits;
		if (fits.Count == 0)
		{
			return;
		}

		var previous = fits.Select(_ => (double?)null).ToList();
		var previousFloors = fits.Select(fit => fit.Floor).ToList();
		foreach (var fit in fits)
		{
			ClearFloor(fit);
		}

		for (var pass = 0; pass < FitPasses; pass++)
		{
			foreach (var fit in fits)
			{
				fit.Element.SetStyle("font-size", NodeScope.Px(fit.Declared));
			}

			Relayout();
			var held = fits.Select(fit => fit.Floor).ToList();
			ProtectFloors(fits, pass < FitPasses - 1);
			var floors = fits.Select(fit => fit.Floor).ToList();
			var floorsMoved = !floors.SequenceEqual(previousFloors);
			previousFloors = floors;
			if (!floors.SequenceEqual(held))
			{
				Relayout();
			}

			var widths = fits.Select(fit => fit.Element.Box.Width.Value).ToList();
			var sizes = new List<double?>();
			for (var index = 0; index < fits.Count; index++)
			{
				sizes.Add(Apply(fits[index], widths[index]));
			}

			Relayout();
			var moved = false;
			for (var index = 0; index < fits.Count; index++)
			{
				var before = previous[index];
				var size = sizes[index];
				if (size is null || before is null ? size != before : Math.Abs(size.Value - before.Value) > FitEpsilon)
				{
					moved = true;
				}
			}

			if (!moved && !floorsMoved)
			{
				return;
			}

			previous = sizes;
		}
	}

	// text-fit.ts protectFloors.
	private void ProtectFloors(List<TextFitEntry> fits, bool mayAdd)
	{
		var rows = new Dictionary<Element, List<(TextFitEntry Fit, double Floor)>>();
		foreach (var fit in fits)
		{
			var row = FloorRow(fit.Element);
			if (!fit.Protectable || fit.Declared is null || fit.Minimum is not { } minimum || row is null)
			{
				ClearFloor(fit);
				continue;
			}

			var floor = NaturalWidth(fit.Element, minimum);
			if (!(floor > 0))
			{
				ClearFloor(fit);
				continue;
			}

			if (!rows.TryGetValue(row, out var candidates))
			{
				candidates = [];
				rows[row] = candidates;
			}

			candidates.Add((fit, floor));
		}

		var decisions = new List<(TextFitEntry Fit, double? Floor)>();
		foreach (var (row, candidates) in rows)
		{
			var room = FloorRoom(row, candidates.Select(candidate => candidate.Fit.Element).ToHashSet());
			var held = candidates
				.Where(candidate => candidate.Fit.Floor is not null)
				.OrderBy(candidate => candidate.Floor);
			var fresh = candidates
				.Where(candidate => candidate.Fit.Floor is null)
				.OrderBy(candidate => candidate.Floor);
			foreach (var candidate in mayAdd ? held.Concat(fresh) : held)
			{
				var whole = candidate.Floor <= room;
				if (whole)
				{
					room -= candidate.Floor;
				}

				decisions.Add((candidate.Fit, whole ? candidate.Floor : null));
			}
		}

		foreach (var (fit, floor) in decisions)
		{
			if (floor is { } value)
			{
				var style = NodeScope.Px(value);
				fit.Element.SetStyle("min-width", style);
				fit.Floor = value;
				fit.FloorStyle = style;
			}
			else
			{
				ClearFloor(fit);
			}
		}
	}

	private static void ClearFloor(TextFitEntry fit)
	{
		if (fit.FloorStyle is null)
		{
			return;
		}

		if (fit.Element.Style.GetValueOrDefault("min-width") == fit.FloorStyle)
		{
			fit.Element.SetStyle("min-width", null);
		}

		fit.Floor = null;
		fit.FloorStyle = null;
	}

	private static Element? FloorRow(Element text)
	{
		var row = text.Parent;
		return row is not null
			&& row.Classes.Contains("widget-stack")
			&& !row.Classes.Contains("widget-stack-clip-start")
			&& row.Computed.IsFlex
			&& !row.Computed.IsColumn
				? row
				: null;
	}

	private static double FloorRoom(Element row, HashSet<Element> candidates)
	{
		var style = row.Computed;
		var items = row.Children
			.Where(child => !child.IsText && child.Computed.Display != "none" && !child.Computed.IsAbsolute)
			.ToList();
		var padding = LayoutEngine.Padding(style, row.Box.Width);
		var border = LayoutEngine.Border(style);
		var gap = style.Px("column-gap", row.Box.Width.Value);
		var room = (row.Box.Width - padding.Horizontal - border.Horizontal).Value
			- gap * Math.Max(0, items.Count - 1);
		foreach (var item in items)
		{
			room -= ItemMinimum(item, row.Box.Width, candidates.Contains(item));
		}

		return room;
	}

	private static double ItemMinimum(Element item, LayoutUnit rowWidth, bool candidate)
	{
		var margin = LayoutEngine.Margin(item.Computed, rowWidth).Horizontal.Value;
		if (candidate)
		{
			return margin;
		}

		if (item.Computed.FlexShrink == 0)
		{
			return item.Box.Width.Value + margin;
		}

		var edges = LayoutEngine.Padding(item.Computed, rowWidth).Horizontal
			+ LayoutEngine.Border(item.Computed).Horizontal;
		var minimum = LayoutEngine.SizeProperty(item, "min-width", rowWidth, true) ?? LayoutUnit.Zero;
		return Math.Max(minimum.Value, edges.Value) + margin;
	}

	private double? Apply(TextFitEntry fit, double available)
	{
		var size = fit.Declared;
		if (size is { } declared && fit.Minimum is { } minimum && available > 0)
		{
			var current = declared;
			for (var step = 0; step < FitSteps; step++)
			{
				var natural = NaturalWidth(fit.Element, current);
				if (natural <= available)
				{
					break;
				}

				var next = Math.Max(minimum, current * available / natural);
				if (next >= current)
				{
					break;
				}

				current = next;
			}

			for (var step = 0; step < NudgeSteps; step++)
			{
				var natural = NaturalWidth(fit.Element, current);
				if (natural <= available)
				{
					break;
				}

				var next = Math.Max(minimum, current * available / natural * NudgeFactor);
				if (next >= current)
				{
					break;
				}

				current = next;
			}

			size = current;
		}

		fit.Element.SetStyle("font-size", NodeScope.Px(size));
		return size;
	}

	// ui-first-fit.component.ts choose and content-fit.ts contentFits: only visibility moves, so no relayout.
	private void ChooseFirstFits()
	{
		if (Host.FirstFits.Count == 0)
		{
			return;
		}

		foreach (var firstFit in Host.FirstFits)
		{
			var candidates = firstFit.Children.Where(child => child.NodeId is not null).ToList();
			var chosen = candidates.Count - 1;
			for (var index = 0; index < candidates.Count - 1; index++)
			{
				if (ContentFits(candidates[index]))
				{
					chosen = index;
					break;
				}
			}

			for (var index = 0; index < candidates.Count; index++)
			{
				candidates[index].SetAttribute("data-first-fit-hidden", index == chosen ? null : "");
			}
		}

		_styles.ResolveTree(Document);
	}

	private bool ContentFits(Element candidate)
	{
		var texts = new[] { candidate }.Concat(candidate.Descendants())
			.Where(element => !element.IsText && element.Classes.Contains("widget-text"))
			.ToList();
		var slack = texts.Select(text => text.Computed.FontSize * DescenderEm).DefaultIfEmpty(0).Max();
		var (right, bottom) = OverflowExtent(candidate);
		if (right > candidate.Box.Width.Value + FitTolerance
			|| bottom > candidate.Box.Height.Value + FitTolerance + slack)
		{
			return false;
		}

		return texts.All(TextFits);
	}

	// The browser's scrollWidth and scrollHeight: descendants count unless a clipping ancestor holds them.
	private static (double Right, double Bottom) OverflowExtent(Element candidate)
	{
		var right = 0d;
		var bottom = 0d;
		var pending = new Stack<Element>(candidate.Children);
		while (pending.Count > 0)
		{
			var element = pending.Pop();
			if (element.IsText || !element.Box.Displayed)
			{
				continue;
			}

			var rect = Geometry.BoundingRect(element, candidate);
			right = Math.Max(right, rect.X + rect.Width);
			bottom = Math.Max(bottom, rect.Y + rect.Height);
			if (!element.Computed.ClipsOverflow)
			{
				foreach (var child in element.Children)
				{
					pending.Push(child);
				}
			}
		}

		return (right, bottom);
	}

	private bool TextFits(Element text)
	{
		if (UnclampedHeight(text) > text.Box.Height.Value + FitTolerance)
		{
			return false;
		}

		if (text.Computed.WhiteSpace != "nowrap")
		{
			return true;
		}

		var style = text.Computed;
		var natural = _layout.Inline.MaxContent(text)
			+ LayoutEngine.Padding(style, null).Horizontal
			+ LayoutEngine.Border(style).Horizontal;
		return natural.Value <= text.Box.Width.Value + TextWidthTolerance;
	}

	public double UnclampedHeight(Element text)
	{
		var style = text.Computed;
		var padding = LayoutEngine.Padding(style, null);
		var border = LayoutEngine.Border(style);
		var content = (text.Box.Width - padding.Horizontal - border.Horizontal).ClampNegativeToZero();
		var lines = InlineLayout.HasInlineContent(text) ? _layout.Inline.BuildLines(text, content).Count : 0;
		var (ascent, descent) = _layout.LineMetrics(text);
		var height = (ascent + descent) * lines + padding.Vertical + border.Vertical;
		return height.Value;
	}

	public double NaturalWidth(Element element, double? fontSize)
	{
		var saved = element.Style.GetValueOrDefault("font-size");
		if (fontSize is { } size)
		{
			element.SetStyle("font-size", NodeScope.Px(size));
		}

		_styles.ResolveTree(Document);
		var style = element.Computed;
		var padding = LayoutEngine.Padding(style, null);
		var border = LayoutEngine.Border(style);
		var width = _layout.Inline.MaxContent(element) + padding.Horizontal + border.Horizontal;
		element.SetStyle("font-size", saved);
		_styles.ResolveTree(Document);
		return width.Value;
	}
}
