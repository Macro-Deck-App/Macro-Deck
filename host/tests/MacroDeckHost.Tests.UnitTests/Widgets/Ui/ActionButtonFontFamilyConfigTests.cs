using System.Text;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Actions;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Widgets.ActionButton;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

[TestFixture]
public class ActionButtonFontFamilyConfigTests
{
	private const string Hangul = "가나다라마바사아자차카타파하";

	[Test]
	public void An_empty_button_opens_in_the_visual_editor_on_a_machine_with_ten_thousand_font_families()
	{
		var host = Render(new { label = "", stateMode = false }, ManyKoreanFamilies(10_000));

		var bytes = UiCanonicalJson.SerializeToUtf8Bytes(host.View.Tree);
		var scan = UiPayloadValidator.Scan(bytes,
			UiPayloadShape.Tree,
			HostUiResourceLimits.MaxHostIconResourceBytes,
			HostUiResourceLimits.MaxHostWidgetTreeBytes);
		var fontFamily = FontFamily(host);

		Assert.Multiple(() =>
		{
			Assert.That(scan.Ok, Is.True, scan.Code);
			Assert.That(FamilyValues(fontFamily), Has.Count.LessThanOrEqualTo(150));
			Assert.That(fontFamily.Text(UiConfigProperties.Description), Is.Not.Empty);
		});
	}

	[Test]
	public void Typing_finds_a_family_beyond_the_first_page_and_reopening_the_list_offers_the_first_page_again()
	{
		var catalog = ManyKoreanFamilies(10_000);
		var host = Render(new { }, catalog);
		var wanted = KoreanFamily(9_876);
		var firstPage = FamilyValues(FontFamily(host));

		FontFamily(host).Raise(UiConfigEvents.Filter, "9876");
		var filtered = FamilyValues(FontFamily(host));
		FontFamily(host).Raise(UiConfigEvents.Open);
		var reopened = FamilyValues(FontFamily(host));

		Assert.Multiple(() =>
		{
			Assert.That(firstPage, Does.Not.Contain(wanted));
			Assert.That(filtered, Is.EqualTo(new[] { wanted }));
			Assert.That(reopened, Is.EqualTo(firstPage));
		});
	}

	[Test]
	public void Each_filter_result_ships_as_a_patch_within_the_patch_limit()
	{
		var host = Render(new { }, ManyKoreanFamilies(10_000));
		host.ClearPatches();

		FontFamily(host).Raise(UiConfigEvents.Filter, "1");
		FontFamily(host).Raise(UiConfigEvents.Filter, "2");
		FontFamily(host).Raise(UiConfigEvents.Open);

		var patchSizes = host.Patches.Select(patch => UiCanonicalJson.SerializeToUtf8Bytes(patch).Length).ToList();
		Assert.Multiple(() =>
		{
			Assert.That(patchSizes, Has.Count.EqualTo(3));
			Assert.That(patchSizes, Has.All.LessThanOrEqualTo(ProtocolLimits.MaxUiPatchBytes));
		});
	}

	[Test]
	public void Picking_a_family_from_a_filtered_list_stores_its_first_face()
	{
		var catalog = ManyKoreanFamilies(10_000);
		var host = Render(new { }, catalog);
		var wanted = KoreanFamily(7_777);

		FontFamily(host).Raise(UiConfigEvents.Filter, "7777");
		FontFamily(host).Change(wanted);

		Assert.That(FontFaceId(host), Is.EqualTo(FontFaceIdentity.Build(wanted, 400, 100, "upright")));
	}

	[Test]
	public void A_saved_family_beyond_the_first_page_is_still_offered_and_shown()
	{
		var saved = KoreanFamily(8_888);
		var host = Render(new { fontFaceId = FontFaceIdentity.Build(saved, 700, 100, "upright") },
			ManyKoreanFamilies(10_000));

		var fontFamily = FontFamily(host);

		Assert.Multiple(() =>
		{
			Assert.That(FamilyValues(fontFamily), Does.Contain(saved));
			Assert.That(fontFamily.Text(UiConfigProperties.Value), Is.EqualTo(saved));
		});
	}

	[Test]
	public void A_machine_with_few_families_still_sees_every_family_and_no_search_hint()
	{
		var host = Render(new { }, new Catalog(["Arial", "Consolas", "Segoe UI"]));

		FontFamily(host).Raise(UiConfigEvents.Filter, "seg");
		FontFamily(host).Raise(UiConfigEvents.Open);
		var fontFamily = FontFamily(host);

		Assert.Multiple(() =>
		{
			Assert.That(FamilyValues(fontFamily), Is.EqualTo(new[] { "Arial", "Consolas", "Segoe UI" }));
			Assert.That(fontFamily.Text(UiConfigProperties.Description), Is.Null.Or.Empty);
		});
	}

	private static UiTestHost Render(object data, IFontCatalog fonts)
	{
		var registry = new FakeIntegrationRegistry();
		var time = new FakeTimeProvider();
		var context = new ActionButtonConfigContext(new ActionProviderProbe(registry,
				new RemoteIconProviderActionRegistry(null!, null!, null!),
				time,
				Serilog.Core.Logger.None),
			TestLocalization.Resolver,
			"en",
			time,
			new Devices.Surfaces.StubIconPackCache(),
			CancellationToken.None);
		var view = new UiView(new UiSurface { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive },
			ActionButtonWidgetConfigView.Build(JsonSerializer.SerializeToElement(data),
				1,
				registry,
				fonts,
				null,
				context));
		context.Attach(view);

		return UiTestHost.Render(view);
	}

	private static UiTestNode FontFamily(UiTestHost host)
	{
		return host.ByType(UiConfigPrimitives.Choice)
			.First(node => node.Id.EndsWith("fontFamily", StringComparison.Ordinal));
	}

	private static string? FontFaceId(UiTestHost host)
	{
		return host.ByType(UiConfigPrimitives.Choice)
			.First(node => node.Id.EndsWith("fontFaceId", StringComparison.Ordinal))
			.Text(UiConfigProperties.Value);
	}

	private static List<string?> FamilyValues(UiTestNode fontFamily)
	{
		return fontFamily.Property(UiConfigProperties.Options)!.Value.EnumerateArray()
			.Select(option => option.GetProperty("value").GetString())
			.Where(value => !string.IsNullOrEmpty(value))
			.ToList();
	}

	private static string KoreanFamily(int index)
	{
		var name = new StringBuilder();
		for (var i = 0; i < 20; i++)
		{
			name.Append(Hangul[(index + i) % Hangul.Length]);
		}

		return $"{name} {index:D5}";
	}

	private static Catalog ManyKoreanFamilies(int count)
	{
		return new Catalog(Enumerable.Range(0, count).Select(KoreanFamily).ToList());
	}

	private sealed class Catalog : IFontCatalog
	{
		private readonly List<FontFaceInfo> _faces;

		public Catalog(IReadOnlyList<string> families)
		{
			_faces = families
				.SelectMany(family => new[]
				{
					new FontFaceInfo(FontFaceIdentity.Build(family, 400, 100, "upright"),
						family,
						400,
						100,
						"upright",
						"Regular",
						true),
					new FontFaceInfo(FontFaceIdentity.Build(family, 700, 100, "upright"),
						family,
						700,
						100,
						"upright",
						"Bold",
						true)
				})
				.ToList();
		}

		public IReadOnlyList<FontFaceInfo> GetFaces()
		{
			return _faces;
		}

		public byte[]? GetFaceFile(string faceId)
		{
			return null;
		}
	}
}
