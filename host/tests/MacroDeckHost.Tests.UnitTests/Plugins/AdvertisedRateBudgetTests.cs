using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Limits;
using MacroDeckHost.Infrastructure;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class AdvertisedRateBudgetTests
{
	private static readonly HostRateLimits _advertised
		= ProtocolDescriptorFactory.CreateLimitsDescriptor().ToHostRateLimits();

	private ManualTimeProvider _time = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new ManualTimeProvider();
	}

	[Test]
	public void The_general_callback_throttle_the_host_registers_admits_exactly_the_advertised_budget()
	{
		using var services = new ServiceCollection()
			.AddSingleton<TimeProvider>(_time)
			.AddSingleton<HostCallbackThrottle>()
			.BuildServiceProvider();
		var throttle = services.GetRequiredService<HostCallbackThrottle>();

		AssertAdmitsExactly(_advertised.HostCallbacks, () => throttle.TryConsume("plugin.a"));
	}

	[Test]
	public void The_ui_resource_throttle_admits_exactly_the_advertised_budget()
	{
		var throttle = new UiResourceCallbackThrottle(_time);

		AssertAdmitsExactly(_advertised.UiResourceRegistrations, () => throttle.TryConsume("plugin.a"));
	}

	[Test]
	public void The_music_player_artwork_throttle_admits_exactly_the_advertised_budget()
	{
		var throttle = new MusicPlayerArtworkCallbackThrottle(_time);

		AssertAdmitsExactly(_advertised.MusicPlayerArtworkRegistrations, () => throttle.TryConsume("plugin.a"));
	}

	[Test]
	public void The_video_stream_throttle_admits_exactly_the_advertised_budget()
	{
		var throttle = new VideoStreamCallbackThrottle(_time);

		AssertAdmitsExactly(_advertised.VideoStreamCalls, () => throttle.TryConsume("plugin.a"));
	}

	[Test]
	public void The_widget_data_write_throttle_admits_exactly_the_advertised_budget()
	{
		var throttle = new WidgetDataWriteThrottle(_time);

		AssertAdmitsExactly(_advertised.WidgetDataWrites, () => throttle.TryConsume("plugin.a"));
	}

	[Test]
	public void A_built_in_integration_reads_the_budgets_a_plugin_is_advertised()
	{
		IIntegrationContext context = new IntegrationContext(null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!);

		Assert.That(context.RateLimits, Is.EqualTo(_advertised));
	}

	private void AssertAdmitsExactly(HostRateLimit? budget, Func<bool> tryConsume)
	{
		Assert.That(budget, Is.Not.Null);
		var burst = Enumerable.Range(0, budget!.Burst + 1).Select(_ => tryConsume()).ToList();
		_time.Advance(TimeSpan.FromSeconds(1));
		var afterASecond = Enumerable.Range(0, budget.PerSecond + 1).Select(_ => tryConsume()).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(burst.Take(budget.Burst), Is.All.True);
			Assert.That(burst[^1], Is.False);
			Assert.That(afterASecond.Take(budget.PerSecond), Is.All.True);
			Assert.That(afterASecond[^1], Is.False);
		});
	}
}
