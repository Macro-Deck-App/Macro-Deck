using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Plugin.Testing.Tests.UnitTests.Support;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Limits;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A44RateLimitsTests
{
	[Test]
	public async Task A_plugins_integration_reads_the_rate_budgets_its_host_advertised()
	{
		var integration = new TestIntegration("test.a44.advertised");
		await using var host = await MacroDeckTestHost.StartAsync();

		var rateLimits = await ConnectAndReadRateLimitsAsync(host, integration);

		Assert.Multiple(() =>
		{
			Assert.That(rateLimits, Is.EqualTo(ProtocolDescriptorFactory.CreateLimitsDescriptor().ToHostRateLimits()));
			Assert.That(rateLimits.HostCallbacks, Is.Not.Null);
			Assert.That(rateLimits.UiResourceRegistrations, Is.Not.Null);
		});
	}

	[Test]
	public async Task A_plugin_connected_to_a_host_that_advertises_no_rate_budgets_reports_them_unknown()
	{
		var integration = new TestIntegration("test.a44.older");
		var olderHostLimits = ProtocolDescriptorFactory.CreateLimitsDescriptor() with
		{
			MaxHostCallbacksPerSecond = null,
			MaxHostCallbackBurst = null,
			MaxUiResourceRegistrationsPerSecond = null,
			MaxUiResourceRegistrationBurst = null,
			MaxMusicPlayerArtworkRegistrationsPerSecond = null,
			MaxMusicPlayerArtworkRegistrationBurst = null,
			MaxWidgetDataWritesPerSecond = null,
			MaxWidgetDataWriteBurst = null,
			MaxWidgetTypeRegistrationsPerSecond = null,
			MaxWidgetTypeRegistrationBurst = null,
			MaxVideoStreamCallsPerSecond = null,
			MaxVideoStreamCallBurst = null,
			MaxMessagingCallsPerSecond = null,
			MaxMessagingCallBurst = null
		};
		await using var host = await MacroDeckTestHost.StartAsync(new MacroDeckTestHostOptions
		{
			Limits = olderHostLimits
		});

		var rateLimits = await ConnectAndReadRateLimitsAsync(host, integration);

		Assert.That(rateLimits, Is.EqualTo(HostRateLimits.Unknown));
	}

	[Test]
	public void The_fake_context_reports_the_real_budgets_until_a_test_sets_others()
	{
		var context = new FakeIntegrationContext();
		IIntegrationContext asContext = context;
		var before = asContext.RateLimits;

		context.RateLimits = new HostRateLimits { HostCallbacks = new HostRateLimit(2, 1) };

		Assert.Multiple(() =>
		{
			Assert.That(before, Is.EqualTo(ProtocolDescriptorFactory.CreateLimitsDescriptor().ToHostRateLimits()));
			Assert.That(asContext.RateLimits.HostCallbacks, Is.EqualTo(new HostRateLimit(2, 1)));
		});
	}

	private static async Task<HostRateLimits> ConnectAndReadRateLimitsAsync(
		MacroDeckTestHost host,
		TestIntegration integration)
	{
		var builder = MacroDeckPlugin.CreatePlugin()
			.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();
		await Wait.UntilAsync(() => integration.Context is not null,
			TimeSpan.FromSeconds(10),
			"the integration was never initialized");

		return integration.Context!.RateLimits;
	}
}
