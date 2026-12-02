using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Infrastructure.Integrations;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
[NonParallelizable]
internal sealed class SvgUiResourceCompositionTests
{
	private InProcessHost _host = null!;

	[OneTimeSetUp]
	public async Task OneTimeSetUp()
	{
		_host = await InProcessHost.StartAsync();
	}

	[OneTimeTearDown]
	public async Task OneTimeTearDown()
	{
		await _host.DisposeAsync();
	}

	[Test]
	public async Task A_built_in_integration_registering_an_svg_in_the_running_host_gets_a_png()
	{
		using var scope = _host.Services.CreateScope();
		var registry = scope.ServiceProvider.GetRequiredService<IIntegrationRegistry>();
		var initializer = scope.ServiceProvider.GetRequiredService<IntegrationInitializer>();
		var store = scope.ServiceProvider.GetRequiredService<IUiResourceStore>();
		var integration = new SvgIntegration();
		await registry.RegisterAsync(integration);

		await initializer.InitializeAsync(integration, "Svg");

		Assert.That(integration.Registered, Is.Not.Null);
		Assert.Multiple(() =>
		{
			Assert.That(integration.Registered!.MediaType, Is.EqualTo("image/png"));
			Assert.That(store.TryGet(integration.Registered.ResourceId, out var served)
				&& served.MediaType == "image/png",
				Is.True);
		});
	}

	private sealed class SvgIntegration : IIntegration
	{
		public string Id => "app.macro-deck.tests.svg";

		public LocalizedText Name => "Svg";

		public string Version => "1.0.0";

		public IReadOnlyList<IActionDefinition> Actions { get; } = [];

		public bool IsInitialized { get; private set; }

		public MacroDeck.Ui.Model.Resources.UiResource? Registered { get; private set; }

		public async Task InitializeAsync(IIntegrationContext context)
		{
			Registered = await context.UiResources.RegisterAsync("logo",
				"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 4 4"><rect width="4" height="4"/></svg>"""u8
					.ToArray(),
				"image/svg+xml");
			IsInitialized = true;
		}

		public Task ShutdownAsync()
		{
			IsInitialized = false;
			return Task.CompletedTask;
		}
	}
}
