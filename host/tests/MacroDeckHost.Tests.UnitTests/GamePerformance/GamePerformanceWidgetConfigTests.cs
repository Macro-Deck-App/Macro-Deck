using System.Globalization;
using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Infrastructure.Integrations;
using MacroDeckHost.Integrations.GamePerformance.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

[TestFixture]
internal sealed class GamePerformanceWidgetConfigTests
{
	[Test]
	public async Task Every_configuration_the_editor_offers_passes_the_widget_schema()
	{
		var registry = TestWidgetTypeProviders.Registry();
		await new WidgetTypeProviderHost(registry, TimeProvider.System, Serilog.Core.Logger.None)
			.StartAsync(new GamePerformanceRig().Integration);
		var schemas = new WidgetDataSchemaProvider(registry);
		Assert.That(registry.TryResolve(GamePerformanceWidgetType.QualifiedId, out var registered), Is.True);
		Assert.That(schemas.TryGet(GamePerformanceWidgetType.QualifiedId, out var schema), Is.True);

		var host = UiTestHost.Render(GamePerformanceWidgetConfigView.Build(JsonSerializer.SerializeToElement(new { })));
		await host.SettleAsync();
		var historyOptions = host.ById(GamePerformanceWidgetType.HistorySecondsKey)
			.Property(UiConfigProperties.Options)!.Value.EnumerateArray()
			.Select(option => option.GetProperty("value").GetString()!)
			.ToList();
		host.ById(GamePerformanceWidgetType.MetricsKey).Change(GamePerformanceMetric.All);
		host.ById(GamePerformanceWidgetType.ShowGameKey).Change(false);

		var edited = new List<JsonElement>();
		foreach (var option in historyOptions)
		{
			host.ById(GamePerformanceWidgetType.HistorySecondsKey).Change(option);
			await host.SettleAsync();
			edited.Add(Compose(host));
		}

		Assert.Multiple(() =>
		{
			Assert.That(historyOptions, Has.Count.EqualTo(GamePerformanceWidgetType.HistorySecondsOptions.Count));
			Assert.That(WidgetDataSchema.Validate(schema!, JsonElement.Parse(registered.Descriptor.DefaultData!)),
				Is.Empty);
			foreach (var data in edited)
			{
				Assert.That(WidgetDataSchema.Validate(schema!, data), Is.Empty, data.GetRawText());
				Assert.That(GamePerformanceWidgetSettings.Parse(data)
						.HistorySeconds.ToString(CultureInfo.InvariantCulture),
					Is.EqualTo(data.GetProperty(GamePerformanceWidgetType.HistorySecondsKey).GetString()));
			}
		});
	}

	private static JsonElement Compose(UiTestHost host)
	{
		return JsonSerializer.SerializeToElement(new Dictionary<string, object?>
		{
			[GamePerformanceWidgetType.MetricsKey]
				= host.ById(GamePerformanceWidgetType.MetricsKey).Property(UiConfigProperties.Value),
			[GamePerformanceWidgetType.HistorySecondsKey]
				= host.ById(GamePerformanceWidgetType.HistorySecondsKey).Text(UiConfigProperties.Value),
			[GamePerformanceWidgetType.ShowGameKey]
				= host.ById(GamePerformanceWidgetType.ShowGameKey).Flag(UiConfigProperties.Value)
		});
	}
}
