using System.Globalization;
using System.Text;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Infrastructure.Rendering;
using MacroDeckHost.Tests.UnitTests.Auth;
using SkiaSharp;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
public class SvgUiResourceRasterizerTests
{
	private const string Open = """<svg xmlns="http://www.w3.org/2000/svg" """
		+ """xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 10 10">""";

	private const string Close = "</svg>";

	private static readonly TimeSpan _budget = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _gateWait = TimeSpan.FromSeconds(5);

	private static readonly byte[] _anySvg = Bytes(Open + Close);

	public static IEnumerable<TestCaseData> HostileDocuments()
	{
		yield return Case("entity expansion",
			"entity",
			"""
			<?xml version="1.0"?>
			<!DOCTYPE svg [<!ENTITY a "aaaaaaaaaa"><!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;">]>
			<svg xmlns="http://www.w3.org/2000/svg"><text>&b;</text></svg>
			""");
		yield return Case("external entity",
			"entity",
			"""
			<!DOCTYPE svg [<!ENTITY x SYSTEM "file:///etc/passwd">]>
			<svg xmlns="http://www.w3.org/2000/svg"><text>&x;</text></svg>
			""");
		yield return Case("script", "script", Open + "<script>alert(1)</script>" + Close);
		yield return Case("script in another namespace",
			"script",
			Open + """<h:script xmlns:h="http://www.w3.org/1999/xhtml">alert(1)</h:script>""" + Close);
		yield return Case("foreign object", "foreignObject", Open + "<foreignObject><div/></foreignObject>" + Close);
		yield return Case("event handler",
			"event handler",
			Open.Replace("viewBox", "onload=\"alert(1)\" viewBox") + Close);
		yield return Case("web image",
			"outside itself",
			Open + """<image href="https://example.com/a.png"/>""" + Close);
		yield return Case("file image",
			"outside itself",
			Open + """<image xlink:href="file:///etc/passwd"/>""" + Close);
		yield return Case("data image",
			"outside itself",
			Open + """<image href="data:image/svg+xml;base64,PHN2Zy8+"/>""" + Close);
		yield return Case("external use", "outside itself", Open + """<use href="other.svg#shape"/>""" + Close);
		yield return Case("web paint",
			"outside itself",
			Open + """<rect width="1" height="1" fill="url(https://e.com/p#g)"/>""" + Close);
		yield return Case("web paint in a style attribute",
			"outside itself",
			Open + """<rect width="1" height="1" style="fill: URL( 'https://e.com/p#g' )"/>""" + Close);
		yield return Case("escape in a foreign-namespace style",
			"backslash",
			Open.Replace("viewBox", "xmlns:x=\"urn:x\" viewBox")
			+ """<rect width="1" height="1" x:style="fill: \75 rl(https://e.com/p)"/>"""
			+ Close);
		yield return Case("web paint in a foreign-namespace style",
			"outside itself",
			Open.Replace("viewBox", "xmlns:x=\"urn:x\" viewBox")
			+ """<rect width="1" height="1" x:style="fill: url(https://e.com/p#g)"/>"""
			+ Close);
		yield return Case("style sheet import",
			"imports",
			Open + "<style>@import 'https://e.com/a.css';</style>" + Close);
		yield return Case("web font",
			"outside itself",
			Open + "<style>@font-face { font-family: f; src: url(https://e.com/f.woff); }</style>" + Close);
		yield return Case("css escape",
			"backslash",
			Open + """<style>rect { fill: \75 rl(https://e.com/p) }</style>""" + Close);
		yield return Case("style sheet processing instruction",
			"processing instruction",
			"""<?xml-stylesheet href="https://e.com/a.css"?>""" + Open + Close);
		yield return Case("root outside the svg namespace", "root", "<svg viewBox=\"0 0 10 10\"></svg>");
		yield return Case("not xml", "well-formed", "<svg");
		yield return Case("use bomb", "expands", UseBomb());
		yield return Case("use cycle",
			"loop",
			Open + """<g id="a"><use href="#b"/></g><g id="b"><use href="#a"/></g>""" + Close);
		yield return Case("turbulence octaves",
			"octaves",
			Open + """<filter id="f"><feTurbulence numOctaves="100"/></filter>""" + Close);
		yield return Case("filter primitive flood", "filter primitives", FilterFlood());
		yield return Case("marker on every vertex", "expands", MarkerFlood());
	}

	[Test]
	public void A_plain_svg_becomes_a_png_512_pixels_on_its_longer_side_with_its_aspect_kept()
	{
		var svg = Bytes("""
						<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100">
						<rect width="200" height="100" fill="#ff0000"/>
						</svg>
						""");

		var result = SvgUiResourceRasterizer.Render(svg);

		Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Rasterized), result.Reason);
		using var bitmap = SKBitmap.Decode(result.Png);
		Assert.Multiple(() =>
		{
			Assert.That(bitmap.Width, Is.EqualTo(512));
			Assert.That(bitmap.Height, Is.EqualTo(256));
			Assert.That(bitmap.GetPixel(256, 128), Is.EqualTo(new SKColor(255, 0, 0)));
		});
	}

	[Test]
	public void References_inside_the_document_are_drawn()
	{
		var svg = Bytes(Open
			+ """<defs><rect id="r" width="10" height="10" fill="#0000ff"/></defs><use xlink:href="#r"/>"""
			+ Close);

		var result = SvgUiResourceRasterizer.Render(svg);

		Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Rasterized), result.Reason);
		using var bitmap = SKBitmap.Decode(result.Png);
		Assert.That(bitmap.GetPixel(256, 256), Is.EqualTo(new SKColor(0, 0, 255)));
	}

	[Test]
	public void A_public_document_type_and_editor_metadata_are_ignored_rather_than_refused()
	{
		var svg = Bytes("""
						<?xml version="1.0" encoding="UTF-8"?>
						<!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">
						<svg xmlns="http://www.w3.org/2000/svg" xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape"
						 viewBox="0 0 10 10" inkscape:export-filename="C:\Users\me\logo.png">
						<rect width="10" height="10" fill="#ff0000"/>
						</svg>
						""");

		var result = SvgUiResourceRasterizer.Render(svg);

		Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Rasterized), result.Reason);
	}

	[Test]
	public void Animations_are_left_out_rather_than_refused()
	{
		var svg = Bytes(Open
			+ """<rect width="10" height="10" fill="#00ff00">"""
			+ """<set attributeName="fill" to="url(https://e.com/p#g)"/><animate attributeName="x" to="5"/></rect>"""
			+ Close);

		var result = SvgUiResourceRasterizer.Render(svg);

		Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Rasterized), result.Reason);
		using var bitmap = SKBitmap.Decode(result.Png);
		Assert.That(bitmap.GetPixel(256, 256), Is.EqualTo(new SKColor(0, 255, 0)));
	}

	[TestCaseSource(nameof(HostileDocuments))]
	public void A_hostile_or_unusable_document_is_refused(string reason, string svg)
	{
		var result = SvgUiResourceRasterizer.Render(Bytes(svg));

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Refused));
			Assert.That(result.Reason, Does.Contain(reason));
		});
	}

	[Test]
	public void Nesting_deeper_than_the_limit_is_refused_without_building_the_tree()
	{
		var depth = 200_000;
		var svg = new StringBuilder(Open);
		svg.Insert(svg.Length, "<g>", depth).Insert(svg.Length, "</g>", depth).Append(Close);

		var result = SvgUiResourceRasterizer.Render(Bytes(svg.ToString()));

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Refused));
			Assert.That(result.Reason, Does.Contain("deep"));
		});
	}

	[Test]
	public void A_document_over_the_size_limit_is_refused_before_it_is_read()
	{
		var tooLarge = new byte[ProtocolLimits.MaxUiResourceBytes + 1];

		var result = new SvgUiResourceRasterizer().Rasterize(tooLarge);

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(SvgRasterizationOutcome.Refused));
			Assert.That(result.Reason, Does.Contain("bytes"));
		});
	}

	[Test]
	public async Task A_drawing_over_its_budget_is_refused_and_keeps_the_next_one_waiting_until_it_ends()
	{
		var time = new ManualTimeProvider();
		using var release = new ManualResetEventSlim();
		var calls = 0;
		var rasterizer = new SvgUiResourceRasterizer(time,
			_budget,
			_gateWait,
			_ =>
			{
				if (Interlocked.Increment(ref calls) == 1)
				{
					release.Wait();
				}

				return new SvgRasterization(SvgRasterizationOutcome.Rasterized, [1]);
			});

		try
		{
			var armed = time.ScheduledCount;
			var overrun = Task.Run(() => rasterizer.Rasterize(_anySvg));
			await time.WaitForScheduleAsync(armed);
			time.Advance(_budget);
			var refused = await overrun;

			armed = time.ScheduledCount;
			var next = Task.Run(() => rasterizer.Rasterize(_anySvg));
			await time.WaitForScheduleAsync(armed);
			var drawingsWhileHeld = Volatile.Read(ref calls);
			release.Set();
			var drawn = await next;

			Assert.Multiple(() =>
			{
				Assert.That(refused.Outcome, Is.EqualTo(SvgRasterizationOutcome.Refused));
				Assert.That(drawingsWhileHeld, Is.EqualTo(1));
				Assert.That(drawn.Outcome, Is.EqualTo(SvgRasterizationOutcome.Rasterized));
			});
		}
		finally
		{
			release.Set();
		}
	}

	[Test]
	public async Task A_caller_waiting_longer_than_the_gate_allows_is_told_the_host_is_busy()
	{
		var time = new ManualTimeProvider();
		using var release = new ManualResetEventSlim();
		var calls = 0;
		var rasterizer = new SvgUiResourceRasterizer(time,
			_budget,
			_gateWait,
			_ =>
			{
				Interlocked.Increment(ref calls);
				release.Wait();
				return new SvgRasterization(SvgRasterizationOutcome.Rasterized, [1]);
			});

		try
		{
			var armed = time.ScheduledCount;
			var first = Task.Run(() => rasterizer.Rasterize(_anySvg));
			await time.WaitForScheduleAsync(armed);
			armed = time.ScheduledCount;
			var second = Task.Run(() => rasterizer.Rasterize(_anySvg));
			await time.WaitForScheduleAsync(armed);

			time.Advance(_gateWait);

			var busy = await second;
			Assert.Multiple(() =>
			{
				Assert.That(busy.Outcome, Is.EqualTo(SvgRasterizationOutcome.Busy));
				Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
			});
			await first;
		}
		finally
		{
			release.Set();
		}
	}

	private static TestCaseData Case(string name, string reason, string svg)
	{
		return new TestCaseData(reason, svg).SetArgDisplayNames(name);
	}

	private static byte[] Bytes(string text)
	{
		return Encoding.UTF8.GetBytes(text);
	}

	private static string UseBomb()
	{
		var svg = new StringBuilder(Open).Append("""<defs><rect id="l0" width="1" height="1"/>""");
		for (var level = 1; level <= 20; level++)
		{
			var below = level - 1;
			svg.Append(CultureInfo.InvariantCulture,
				$"""<g id="l{level}"><use href="#l{below}"/><use href="#l{below}"/></g>""");
		}

		return svg.Append("""</defs><use href="#l20"/>""").Append(Close).ToString();
	}

	private static string FilterFlood()
	{
		var svg = new StringBuilder(Open).Append("""<filter id="f">""");
		for (var index = 0; index < 300; index++)
		{
			svg.Append("""<feGaussianBlur stdDeviation="1"/>""");
		}

		return svg.Append("""</filter><rect width="10" height="10" filter="url(#f)"/>""").Append(Close).ToString();
	}

	private static string MarkerFlood()
	{
		var svg = new StringBuilder(Open).Append("""<marker id="m">""");
		for (var index = 0; index < 50; index++)
		{
			svg.Append("""<circle r="1"/>""");
		}

		svg.Append("""</marker><g marker-mid="url(#m)"><path d="M0 0""");
		for (var index = 0; index < 1000; index++)
		{
			svg.Append(CultureInfo.InvariantCulture, $" L{index % 10} {index % 7}");
		}

		return svg.Append("\"/></g>").Append(Close).ToString();
	}
}
