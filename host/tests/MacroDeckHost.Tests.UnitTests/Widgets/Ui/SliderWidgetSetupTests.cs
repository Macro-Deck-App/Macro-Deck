using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Tests.UnitTests.Devices.Surfaces;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Widgets.Slider;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

[TestFixture]
public class SliderWidgetSetupTests
{
	private const string CpuUsage = "system_cpu_usage_percent";
	private const string Volume = "volume";

	[Test]
	public void The_setup_offers_only_writable_numeric_variables()
	{
		var picker = Setup().ById("valueVariable");

		Assert.Multiple(() =>
		{
			Assert.That(picker.Type, Is.EqualTo(UiConfigPrimitives.VariablePicker));
			Assert.That(picker.Flag(UiConfigProperties.WritableOnly), Is.True);
			Assert.That(picker.Property(UiConfigProperties.VariableTypes)!.Value.EnumerateArray()
					.Select(t => t.GetString()),
				Is.EqualTo(new[] { "numeric" }));
		});
	}

	[Test]
	public void Picking_a_variable_titles_the_slider_with_its_display_name()
	{
		var host = Setup();

		host.ById("valueVariable").Change(CpuUsage);

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("valueVariable").Text(UiConfigProperties.Value), Is.EqualTo(CpuUsage));
			Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("CPU usage"));
		});
	}

	[Test]
	public void A_variable_without_a_display_name_titles_the_slider_with_its_name()
	{
		var host = Setup();

		host.ById("valueVariable").Change(Volume);

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo(Volume));
	}

	[Test]
	public void Picking_another_variable_replaces_the_title_the_first_pick_suggested()
	{
		var host = Setup();

		host.ById("valueVariable").Change(CpuUsage);
		host.ById("valueVariable").Change(Volume);

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo(Volume));
	}

	[Test]
	public void A_title_the_user_typed_survives_any_later_pick()
	{
		var host = Setup();

		host.ById("valueVariable").Change(CpuUsage);
		host.ById("label").Change("Fans");
		host.ById("valueVariable").Change(Volume);

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Fans"));
	}

	[Test]
	public void The_editor_titles_an_untitled_slider_when_a_variable_is_bound()
	{
		var host = Editor(new { label = "" });

		host.ById("valueVariable").Change(CpuUsage);
		host.ById("valueVariable").Change(Volume);

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo(Volume));
	}

	[Test]
	public void The_editor_never_replaces_a_title_the_slider_already_has()
	{
		var host = Editor(new { label = "Master" });

		host.ById("valueVariable").Change(CpuUsage);

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Master"));
	}

	[Test]
	public async Task The_slider_serves_its_setup_surface_and_declines_another_types()
	{
		var provider = SliderWidgetConfigTests.Provider();

		var own = await provider.CreateSessionAsync(
			new UiSessionRequest { Surface = SetupSurface(WidgetTypeIds.Slider), UiModelVersion = 1 },
			CancellationToken.None);
		var foreign = await provider.CreateSessionAsync(
			new UiSessionRequest { Surface = SetupSurface(WidgetTypeIds.Clock), UiModelVersion = 1 },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(provider.HasSetup, Is.True);
			Assert.That(own, Is.Not.Null);
			Assert.That(foreign, Is.Null);
		});
	}

	private static UiTestHost Setup()
	{
		return UiTestHost.Render(SliderWidgetSetupView.Build(JsonSerializer.SerializeToElement(new { label = "" }),
			new SliderTitleSuggestion(Registry(), null, Resolve)));
	}

	private static UiTestHost Editor(object data)
	{
		return UiTestHost.Render(SliderWidgetConfigView.Build(JsonSerializer.SerializeToElement(data),
			Registry(),
			new StubIconPackCache(),
			new TestFontCatalog(),
			null,
			Resolve));
	}

	private static string? Resolve(LocalizedText text)
	{
		return text.Literal;
	}

	private static VariableRegistry Registry()
	{
		var registry = new VariableRegistry();
		registry.Upsert(Variable(CpuUsage,
			new VariablePresentation(LocalizedText.FromLiteral("CPU usage"), null, default)));
		registry.Upsert(Variable(Volume, null));

		return registry;
	}

	private static VariableEntity Variable(string name, VariablePresentation? presentation)
	{
		return new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = name,
			Scope = VariableScope.Global,
			Type = VariableType.Numeric,
			Classification = VariableClassification.User,
			Value = "50",
			Presentation = presentation,
			UpdatedAt = DateTime.UtcNow
		};
	}

	private static UiSurface SetupSurface(string widgetType)
	{
		return new UiSurface
		{
			Kind = UiSurfaceKinds.Config,
			SessionMode = UiSessionModes.Exclusive,
			Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
			{
				[UiConfigSurfaceAttributes.EntryPoint]
					= JsonSerializer.SerializeToElement(UiConfigEntryPoints.WidgetSetup),
				[UiConfigSurfaceAttributes.WidgetType] = JsonSerializer.SerializeToElement(widgetType),
				[UiConfigSurfaceAttributes.WidgetData] = JsonSerializer.SerializeToElement(new { label = "" })
			}
		};
	}
}
