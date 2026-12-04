using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.Integrations;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Plugins.Runtime;

[TestFixture]
internal sealed class PluginRunPolicyTests
{
	private const string PluginId = "com.example.plugin";

	private ManualTimeProvider _time = null!;
	private IntegrationRegistry _integrations = null!;
	private PluginSetupHolds _holds = null!;
	private PluginRunPolicy _policy = null!;

	[SetUp]
	public async Task SetUp()
	{
		var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
		_integrations = new IntegrationRegistry(scopeFactory,
			new IntegrationLifecycleTests.FakeIntegrationStateStore(),
			Serilog.Core.Logger.None);
		await _integrations.RegisterAsync(StubIntegration.Create(PluginId), IntegrationOrigin.Plugin);
		_time = new ManualTimeProvider();
		_holds = new PluginSetupHolds(_time);
		_policy = new PluginRunPolicy(_integrations, _holds);
	}

	[Test]
	public void A_plugin_whose_integration_was_never_switched_may_run()
	{
		Assert.That(_policy.MayRun(PluginId), Is.True);
	}

	[Test]
	public void A_plugin_whose_integration_is_switched_off_may_not_run_until_it_is_switched_on_again()
	{
		_integrations.SetEnabled(PluginId, false);
		var whileOff = _policy.MayRun(PluginId);

		_integrations.SetEnabled(PluginId, true);
		var whileOn = _policy.MayRun(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(whileOff, Is.False);
			Assert.That(whileOn, Is.True);
		});
	}

	[Test]
	public void A_switched_off_plugin_may_run_for_as_long_as_a_setup_holds_it()
	{
		_integrations.SetEnabled(PluginId, false);

		var first = _holds.Acquire(PluginId);
		var second = _holds.Acquire(PluginId);
		var whileHeldTwice = _policy.MayRun(PluginId);
		_holds.Release(PluginId, first);
		_holds.Release(PluginId, first);
		var whileHeldOnce = _policy.MayRun(PluginId);
		_holds.Release(PluginId, second);
		var afterRelease = _policy.MayRun(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(whileHeldTwice, Is.True);
			Assert.That(whileHeldOnce, Is.True, "a second open setup still needs the plugin");
			Assert.That(afterRelease, Is.False);
		});
	}

	[Test]
	public void A_setup_hold_nobody_renews_or_releases_stops_counting_after_its_idle_lifetime()
	{
		_integrations.SetEnabled(PluginId, false);
		_holds.Acquire(PluginId);

		_time.Advance(PluginSetupHolds.IdleLifetime - TimeSpan.FromSeconds(1));
		var justBeforeTheLifetime = _policy.MayRun(PluginId);
		_time.Advance(TimeSpan.FromSeconds(2));
		var afterTheLifetime = _policy.MayRun(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(justBeforeTheLifetime, Is.True);
			Assert.That(afterTheLifetime,
				Is.False,
				"a setup that was walked away from must not run the plugin forever");
		});
	}

	[Test]
	public void A_renewed_setup_hold_keeps_counting_past_the_lifetime_it_started_with()
	{
		_integrations.SetEnabled(PluginId, false);
		var hold = _holds.Acquire(PluginId);

		_time.Advance(PluginSetupHolds.IdleLifetime - TimeSpan.FromMinutes(1));
		_holds.Renew(PluginId, hold);
		_time.Advance(PluginSetupHolds.IdleLifetime - TimeSpan.FromMinutes(1));
		var afterRenewal = _policy.MayRun(PluginId);
		_time.Advance(TimeSpan.FromMinutes(2));
		var onceIdleAgain = _policy.MayRun(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(afterRenewal, Is.True);
			Assert.That(onceIdleAgain, Is.False);
		});
	}

	[Test]
	public void A_setup_hold_on_one_plugin_does_not_let_another_switched_off_plugin_run()
	{
		_integrations.SetEnabled(PluginId, false);

		_holds.Acquire("com.example.other");

		Assert.That(_policy.MayRun(PluginId), Is.False);
	}
}
