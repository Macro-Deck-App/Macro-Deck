using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A45HostBrowserFakeTests
{
	private static readonly Uri _page = new("https://example.atlassian.net/browse/MD-1");

	[Test]
	public async Task An_integration_under_the_harness_opens_a_page_and_the_test_sees_it()
	{
		var integration = new OpeningIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));

		await harness.InitializeIntegrationsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(integration.Supported, Is.True);
			Assert.That(integration.Result, Is.EqualTo(HostBrowserOpenResult.Opened));
			Assert.That(harness.Context.Browser.Opened, Is.EqualTo(new[] { _page }));
		});
	}

	[Test]
	public async Task A_refusal_the_test_sets_reaches_the_integration_and_nothing_is_recorded()
	{
		var integration = new OpeningIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));
		harness.Context.Browser.NextResult = HostBrowserOpenResult.OutsideInteraction;

		await harness.InitializeIntegrationsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(integration.Result, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(harness.Context.Browser.Opened, Is.Empty);
		});
	}

	[Test]
	public async Task An_unsupported_browser_answers_unsupported()
	{
		var browser = new FakeHostBrowser { IsSupported = false };

		Assert.That(await browser.OpenAsync(_page), Is.EqualTo(HostBrowserOpenResult.Unsupported));
	}

	private sealed class OpeningIntegration : IPluginIntegration
	{
		public bool Supported { get; private set; }

		public HostBrowserOpenResult? Result { get; private set; }

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			Supported = context.Browser.IsSupported;
			Result = await context.Browser.OpenAsync(_page);
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}
}
