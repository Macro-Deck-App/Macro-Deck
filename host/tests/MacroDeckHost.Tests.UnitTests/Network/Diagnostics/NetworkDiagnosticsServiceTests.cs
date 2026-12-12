using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Network.Diagnostics;
using MacroDeckHost.Application.Services;
using static MacroDeckHost.Tests.UnitTests.Network.ConnectAddressesTests;

namespace MacroDeckHost.Tests.UnitTests.Network.Diagnostics;

[TestFixture]
internal sealed class NetworkDiagnosticsServiceTests
{
	private const string Host = @"C:\Program Files\Macro Deck\host\MacroDeckHost.exe";

	[Test]
	public async Task The_fix_installs_the_rule_under_the_product_name_when_the_rule_is_missing()
	{
		var installer = new FakeInstaller();
		var service = Service(installer, MissingRule());

		var outcome = await service.FixFirewall(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(FirewallFixOutcome.Fixed));
			Assert.That(installer.Calls, Is.EqualTo(new[] { (Host, "Macro Deck") }));
		});
	}

	[Test]
	public async Task The_fix_does_nothing_while_the_rule_is_fine()
	{
		var installer = new FakeInstaller();
		var allowed = MissingRule() with
		{
			Rules =
			[
				new WindowsFirewallRuleFacts(true,
					true,
					true,
					WindowsFirewallProfiles.All,
					WindowsFirewallProtocol.Tcp,
					Host,
					null)
			]
		};

		var outcome = await Service(installer, allowed).FixFirewall(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(FirewallFixOutcome.NotAvailable));
			Assert.That(installer.Calls, Is.Empty);
		});
	}

	[Test]
	public async Task No_fix_is_offered_for_a_program_the_command_cannot_be_run_for()
	{
		var installer = new FakeInstaller { Usable = false };
		var service = Service(installer, MissingRule());

		var report = await service.Run(CancellationToken.None);
		var outcome = await service.FixFirewall(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(report.FirewallFixAvailable, Is.False);
			Assert.That(outcome, Is.EqualTo(FirewallFixOutcome.NotAvailable));
			Assert.That(installer.Calls, Is.Empty);
		});
	}

	[Test]
	public async Task A_second_fix_while_one_waits_for_the_windows_prompt_is_refused()
	{
		var installer = new FakeInstaller { Pending = new TaskCompletionSource<FirewallFixOutcome>() };
		var service = Service(installer, MissingRule());

		var first = service.FixFirewall(CancellationToken.None);
		var second = await service.FixFirewall(CancellationToken.None);
		installer.Pending.SetResult(FirewallFixOutcome.Fixed);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(second, Is.EqualTo(FirewallFixOutcome.Busy));
			Assert.That(await first, Is.EqualTo(FirewallFixOutcome.Fixed));
		});
	}

	[Test]
	public async Task A_prompt_nobody_answers_times_out_and_frees_the_fix_again()
	{
		var installer = new FakeInstaller { Pending = new TaskCompletionSource<FirewallFixOutcome>() };
		var service = Service(installer, MissingRule(), TimeSpan.FromMilliseconds(50));

		var first = await service.FixFirewall(CancellationToken.None);
		installer.Pending = null;
		var second = await service.FixFirewall(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo(FirewallFixOutcome.TimedOut));
			Assert.That(second, Is.EqualTo(FirewallFixOutcome.Fixed));
		});
	}

	[Test]
	public async Task A_declined_prompt_is_reported_as_declined()
	{
		var installer = new FakeInstaller { Result = FirewallFixOutcome.Declined };

		Assert.That(await Service(installer, MissingRule()).FixFirewall(CancellationToken.None),
			Is.EqualTo(FirewallFixOutcome.Declined));
	}

	private static WindowsFirewallFacts MissingRule()
	{
		return new WindowsFirewallFacts(WindowsFirewallProfiles.Private,
			WindowsFirewallProfiles.All,
			WindowsFirewallProfiles.None,
			WindowsFirewallProfiles.None,
			false,
			true,
			[],
			new Dictionary<Guid, WindowsFirewallProfiles>());
	}

	private static NetworkDiagnosticsService Service(
		FakeInstaller installer,
		WindowsFirewallFacts facts,
		TimeSpan? timeout = null)
	{
		return new NetworkDiagnosticsService(new FakeHostListenerState(),
			new FixedAddresses(),
			new FixedInspector(facts),
			installer,
			new ProductionBuild(),
			Host,
			timeout ?? TimeSpan.FromSeconds(10));
	}

	private sealed class FakeInstaller : IHostFirewallRuleInstaller
	{
		public List<(string Program, string RuleName)> Calls { get; } = [];

		public TaskCompletionSource<FirewallFixOutcome>? Pending { get; set; }

		public FirewallFixOutcome Result { get; init; } = FirewallFixOutcome.Fixed;

		public bool Usable { get; init; } = true;

		public bool CanInstall(string programPath)
		{
			return Usable;
		}

		public Task<FirewallFixOutcome> Install(
			string programPath,
			string ruleName,
			CancellationToken cancellationToken)
		{
			Calls.Add((programPath, ruleName));
			return Pending?.Task ?? Task.FromResult(Result);
		}
	}

	private sealed class FixedInspector(WindowsFirewallFacts facts) : IHostFirewallInspector
	{
		public Task<HostFirewallFacts> Inspect(string programPath, CancellationToken cancellationToken)
		{
			return Task.FromResult(new HostFirewallFacts { Windows = facts });
		}
	}

	private sealed class FixedAddresses : ILocalInterfaceAddressProvider
	{
		public IReadOnlyList<LocalInterfaceAddress> GetInterfaceAddresses()
		{
			return [Address("192.168.20.13", NetworkAdapterKind.Lan)];
		}
	}

	private sealed class ProductionBuild : IBuildEnvironment
	{
		public string Version => "3.0.0";

		public bool IsBeta => false;

		public BuildChannel Channel => BuildChannel.Production;
	}
}
