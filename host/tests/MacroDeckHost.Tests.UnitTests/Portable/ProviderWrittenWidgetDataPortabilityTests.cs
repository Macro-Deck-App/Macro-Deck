using System.Text.Json;
using MacroDeckHost.Application.Portable;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Portable;

[TestFixture]
public class ProviderWrittenWidgetDataPortabilityTests
{
	private const string Owner = "com.example.counter";

	private PortabilityTestHarness _harness = null!;
	private ServiceProvider _services = null!;
	private WidgetDataWriter _writer = null!;

	[SetUp]
	public void SetUp()
	{
		_harness = new PortabilityTestHarness();
		var widgetService = new WidgetService(_harness.FolderCache,
			_harness.ProfileCache,
			_harness.Icons.Mediator,
			new WidgetSecretScrubber(_harness.Secrets),
			new WidgetSecretCloner(_harness.Secrets),
			_harness.VariableCloner);
		_services = new ServiceCollection().AddSingleton<IWidgetService>(widgetService).BuildServiceProvider();
		_writer = new WidgetDataWriter(_harness.FolderCache,
			new WidgetDataSchemaProvider(new WidgetTypeRegistry(new RecordingMediator())),
			new WidgetDataWriteLock(),
			_services.GetRequiredService<IServiceScopeFactory>());
	}

	[TearDown]
	public async Task TearDown()
	{
		await _services.DisposeAsync();
		_harness.Dispose();
	}

	[Test]
	public async Task A_profile_export_and_a_widget_export_carry_the_data_the_provider_wrote()
	{
		var (profile, folder, widget) = await _harness.SeedProfile("""{"count":1}""");
		widget.Type = Owner + "::counter";
		var written = await _writer.WriteAsync(Owner, widget.Id.ToString(), Json("""{"count":7}"""));

		var profileExport = await _harness.ProfileService.Export(profile.Id,
			PortableExportOptions.Default,
			CancellationToken.None);
		var profileImport = await _harness.ProfileService.Import(profileExport.Data!, null, CancellationToken.None);
		var widgetExport = await _harness.WidgetService.Export(folder.Id,
			[widget.Id],
			PortableExportOptions.Default,
			CancellationToken.None);
		var widgetImport = await _harness.WidgetService.Import(folder.Id,
			2,
			2,
			widgetExport.Data!,
			null,
			CancellationToken.None);

		var importedProfileWidget = _harness.FolderCache.GetFoldersByProfileId(profileImport.Data!.Id)
			.Single()
			.Widgets
			.Single();
		Assert.Multiple(() =>
		{
			Assert.That(written.Success, Is.True);
			Assert.That(Count(importedProfileWidget.Data), Is.EqualTo(7));
			Assert.That(Count(widgetImport.Data!.Single().Data), Is.EqualTo(7));
		});
	}

	private static int Count(string? data)
	{
		using var document = JsonDocument.Parse(data!);
		return document.RootElement.GetProperty("count").GetInt32();
	}

	private static JsonElement Json(string text)
	{
		using var document = JsonDocument.Parse(text);
		return document.RootElement.Clone();
	}
}
