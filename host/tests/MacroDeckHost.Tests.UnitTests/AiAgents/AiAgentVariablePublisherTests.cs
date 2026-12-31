using System.Security.Cryptography;
using System.Text;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Variables;
using Serilog.Core;
using static MacroDeckHost.Tests.UnitTests.AiAgents.AiAgentTesting;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

[TestFixture]
internal sealed class AiAgentVariablePublisherTests
{
	private const string ClaudeId = "com.example.claude";
	private const string CodexId = "com.example.codex";
	private const string MeterId = "com.example.meter";

	private FakeAiAgents _claude = null!;
	private FakeAiAgents _codex = null!;
	private UsageOnlyAgents _meter = null!;
	private AiAgentWorld _world = null!;
	private VariableCatalogHarness _variables = null!;
	private AiAgentVariablePublisher _publisher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_claude = new FakeAiAgents(ClaudeId)
		{
			ProviderName = "Claude Code",
			Sessions =
			[
				Session("one"),
				Session("two"),
				Session("three", AiAgentSessionStatus.Idle)
			],
			Requests =
			[
				Request("approve") with { SessionId = "two" },
				Request("confirm", AiAgentRequestKind.Confirmation),
				Request("pick", AiAgentRequestKind.SingleChoice, "a", "b"),
				Request("other", AiAgentRequestKind.Unknown)
			],
			Accounts =
			[
				Account("me",
					new AiAgentUsageLimit
					{
						Id = "week",
						Name = "Weekly limit",
						UsedPercent = 72.4,
						ResetsAt = Noon.AddMinutes(90).AddSeconds(10)
					})
			]
		};
		_codex = new FakeAiAgents(CodexId)
		{
			ProviderName = "Codex",
			Sessions = [Session("main")],
			Requests = [Request("say", AiAgentRequestKind.Text)]
		};
		_meter = new UsageOnlyAgents(MeterId)
		{
			Accounts =
			[
				Account("work", new AiAgentUsageLimit { Id = "week", Name = "Weekly limit", UsedPercent = 10 }),
				Account("home",
					new AiAgentUsageLimit { Id = "week", Name = "Weekly limit", UsedPercent = 20 },
					new AiAgentUsageLimit { Id = "cost", Name = "Cost", Used = 12, Unit = AiAgentUsageUnits.Currency })
			]
		};
		_world = new AiAgentWorld(_claude, _codex, _meter);
		_variables = new VariableCatalogHarness();
		_publisher = new AiAgentVariablePublisher(_world.Hub,
			_variables.ScopeFactory,
			TestLocalization.Resolver,
			_world.Time,
			Logger.None);
		await _publisher.StartAsync(CancellationToken.None);
		await _world.SyncAsync();
	}

	[TearDown]
	public async Task TearDown()
	{
		await _publisher.StopAsync(CancellationToken.None);
		_publisher.Dispose();
		_world.Dispose();
	}

	private static string Hash(string reference)
	{
		return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference)))[..8];
	}

	private string WeekLimit(string suffix)
	{
		var reference = _world.Hub.Snapshot.Accounts.Single(account => account.IntegrationId == ClaudeId)
			.Limits.Single()
			.Ref;
		return $"ai_limit_claude_code_weekly_limit_account_me_{Hash(reference)}_{suffix}";
	}

	private static string Agent(string slug, string integrationId, string suffix)
	{
		return $"ai_agent_{slug}_{Hash(integrationId)}_{suffix}";
	}

	private VariableEntity? Variable(string name)
	{
		return _variables.Registry.FindByName(VariableScope.Global, null, name);
	}

	private object? ValueOf(string name)
	{
		return Variable(name) is { } variable
			? VariableValueSerializer.Deserialize(variable.Type, variable.Value)
			: null;
	}

	private List<VariableEntity> MeterVariables()
	{
		return _variables.Registry.GetAll().Where(variable => variable.OwnerIntegrationId == MeterId).ToList();
	}

	private static async Task WaitUntil(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (!condition() && DateTime.UtcNow < deadline)
		{
			await Task.Delay(10);
		}

		Assert.That(condition(), Is.True, "timed out waiting for the AI agent variables");
	}

	private Dictionary<string, object?> Counts(Func<string, string> nameOf)
	{
		return new[] { "open_requests", "open_approvals", "open_questions", "running_sessions", "waiting_sessions" }
			.ToDictionary(suffix => suffix, suffix => ValueOf(nameOf(suffix)));
	}

	[Test]
	public async Task Open_requests_and_sessions_are_counted_per_agent_and_across_all_agents()
	{
		// The publisher can write several snapshots while the hub catches up, so the first counts can be partial.
		await Assert.MultipleAsync(() =>
		{
			Assert.That(() => Counts(suffix => $"ai_agents_{suffix}"),
				Is.EquivalentTo(new Dictionary<string, object?>
				{
					["open_requests"] = 5m,
					["open_approvals"] = 2m,
					["open_questions"] = 2m,
					["running_sessions"] = 2m,
					["waiting_sessions"] = 1m
				}).After(5000, 10));
			Assert.That(() => Counts(suffix => Agent("claude_code", ClaudeId, suffix)),
				Is.EquivalentTo(new Dictionary<string, object?>
				{
					["open_requests"] = 4m,
					["open_approvals"] = 2m,
					["open_questions"] = 1m,
					["running_sessions"] = 1m,
					["waiting_sessions"] = 1m
				}).After(5000, 10));
			Assert.That(Variable(Agent("claude_code", ClaudeId, "open_requests"))!.OwnerIntegrationId,
				Is.EqualTo(ClaudeId));
			Assert.That(Variable("ai_agents_open_requests")!.OwnerIntegrationId,
				Is.EqualTo(AiAgentWidgetTypes.OwnerId));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_usage_limit_reports_its_share_and_the_minutes_until_it_resets()
	{
		await WaitUntil(() => Variable(WeekLimit("current")) is not null);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(ValueOf(WeekLimit("used_percent")), Is.EqualTo(72m));
			Assert.That(ValueOf(WeekLimit("remaining_percent")), Is.EqualTo(28m));
			Assert.That(ValueOf(WeekLimit("resets_in_minutes")), Is.EqualTo(91m));
			Assert.That(ValueOf(WeekLimit("current")), Is.EqualTo(true));
			Assert.That(Variable(WeekLimit("used_percent"))!.Unit, Is.EqualTo("%"));
			Assert.That(Variable(WeekLimit("used_percent"))!.OwnerIntegrationId, Is.EqualTo(ClaudeId));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task The_reset_countdown_follows_the_clock_without_a_new_reading()
	{
		await WaitUntil(() => ValueOf(WeekLimit("resets_in_minutes")) is 91m);
		var reads = _claude.UsageReads;

		_world.Time.Advance(TimeSpan.FromMinutes(30));

		await WaitUntil(() => ValueOf(WeekLimit("resets_in_minutes")) is 61m);
		Assert.That(_claude.UsageReads, Is.EqualTo(reads));
	}

	[Test]
	public async Task An_agent_that_is_withdrawn_counts_nothing_and_marks_its_limits_as_out_of_date()
	{
		await WaitUntil(() => ValueOf(WeekLimit("current")) is true);

		_world.Hub.Withdraw(ClaudeId);

		await WaitUntil(() => ValueOf(WeekLimit("current")) is false);
		await Assert.MultipleAsync(() =>
		{
			Assert.That(ValueOf(Agent("claude_code", ClaudeId, "open_requests")), Is.EqualTo(0m));
			Assert.That(ValueOf(Agent("claude_code", ClaudeId, "running_sessions")), Is.EqualTo(0m));
			Assert.That(ValueOf("ai_agents_open_requests"), Is.EqualTo(1m));
			Assert.That(ValueOf(WeekLimit("used_percent")), Is.EqualTo(72m));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Limits_of_the_same_name_in_two_accounts_are_told_apart_by_their_account()
	{
		await WaitUntil(() => MeterVariables()
				.Count(variable => variable.Name.EndsWith("_current",
					StringComparison.Ordinal))
			== 3);

		var weekly = MeterVariables()
			.Where(variable => variable.Name.EndsWith("_used_percent", StringComparison.Ordinal))
			.ToDictionary(variable => variable.Name[..^"_12345678_used_percent".Length],
				variable => TestLocalization.Resolve(variable.Presentation!.DisplayName));

		Assert.That(weekly.Keys,
			Is.EquivalentTo(new[]
			{
				"ai_limit_meter_weekly_limit_account_work",
				"ai_limit_meter_weekly_limit_account_home"
			}));
		Assert.That(weekly.Values.Distinct().Count(), Is.EqualTo(2));
	}

	[Test]
	public async Task A_limit_without_a_share_gets_no_percent_variables()
	{
		await WaitUntil(() => MeterVariables()
			.Any(variable => variable.Name.StartsWith("ai_limit_meter_cost_",
				StringComparison.Ordinal)));

		var cost = MeterVariables()
			.Where(variable => variable.Name.StartsWith("ai_limit_meter_cost_", StringComparison.Ordinal))
			.Select(variable => variable.Name)
			.ToList();

		Assert.That(cost.Where(name => name.EndsWith("_percent", StringComparison.Ordinal)), Is.Empty);
		Assert.That(cost, Has.Some.EndsWith("_resets_in_minutes").And.Some.EndsWith("_current"));
	}

	[Test]
	public async Task An_integration_that_only_reports_usage_gets_no_count_variables()
	{
		await WaitUntil(() => MeterVariables()
				.Count(variable => variable.Name.EndsWith("_current",
					StringComparison.Ordinal))
			== 3);

		Assert.That(
			MeterVariables().Where(variable => !variable.Name.StartsWith("ai_limit_", StringComparison.Ordinal)),
			Is.Empty);
	}

	[Test]
	public async Task A_limit_the_agent_no_longer_reports_loses_its_variables()
	{
		var usedPercent = WeekLimit("used_percent");
		await WaitUntil(() => Variable(usedPercent) is not null);

		_claude.Accounts = [Account("me")];
		await _world.SyncAsync(ClaudeId, AiAgentDataSection.Usage);

		await WaitUntil(() => _variables.Registry.GetAll()
			.All(variable => !variable.Name.StartsWith("ai_limit_claude",
				StringComparison.Ordinal)));
		Assert.That(Variable(Agent("claude_code", ClaudeId, "open_requests")), Is.Not.Null);
	}

	private sealed class UsageOnlyAgents(string id) : IIntegration, IAiAgentUsageProvider
	{
		public string Id { get; } = id;

		public LocalizedText Name => "Meter";

		public string Version => "1.0.0";

		public string ProviderName => "Meter";

		public string? AccentColor => null;

		public bool IsInitialized => true;

		public IReadOnlyList<IActionDefinition> Actions => [];

		public IReadOnlyList<AiAgentUsageAccount> Accounts { get; init; } = [];

		public event EventHandler<AiAgentChangedEventArgs>? Changed
		{
			add { }
			remove { }
		}

		public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(Accounts);
		}

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}
}
