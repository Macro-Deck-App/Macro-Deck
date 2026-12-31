using MacroDeck.Plugin.Hosting.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Sdk;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.Capabilities;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.BackgroundServices;
using MacroDeckHost.Tests.PluginContractTests.Harness;
using Microsoft.Extensions.Hosting;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
internal sealed class AiAgentContractTests : CapabilityContractFixture
{
	private static readonly DateTimeOffset _noon = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

	private Task<IIntegration> ConnectAsync(params IPluginIntegration[] integrations)
	{
		return ConnectAsTheSdkDeclaresAsync([new AiAgentCapabilityHandler(integrations, TestMetadata.Default)]);
	}

	private static TestAiAgentIntegration Agent()
	{
		return new TestAiAgentIntegration
		{
			ProviderName = "Example Agent",
			AccentColor = "#d97757",
			Sessions =
			[
				new AiAgentSession
				{
					Id = "s1", Title = "Fix the login", Description = "Login fails on Safari", AgentName = "Coder",
					Model = "large", Kind = AiAgentSessionKinds.Coding, Project = "Website",
					WorkingDirectory = "/work/site", Status = AiAgentSessionStatus.WaitingForUser,
					Activity = "Waiting", StartedAt = _noon.AddHours(-1), LastActivityAt = _noon,
					AcceptsPrompts = true, SupportedControls = [AiAgentSessionControl.Stop],
					Icon = AiAgentIcon.PluginIcon("brand", "coder"), AccentColor = "#5e6ad2"
				}
			],
			Requests =
			[
				new AiAgentRequest
				{
					Id = "r1", SessionId = "s1", Kind = AiAgentRequestKind.MultipleChoice, Title = "Which files?",
					Message = "Pick up to two.",
					Options =
					[
						new AiAgentRequestOption
						{
							Id = "a", Label = "a.cs", Description = "The first",
							Style = AiAgentOptionStyle.Primary
						},
						new AiAgentRequestOption { Id = "b", Label = "b.cs" }
					],
					MinSelections = 0, MaxSelections = 2, CreatedAt = _noon, ExpiresAt = _noon.AddYears(50),
					IsDismissible = true
				}
			],
			Accounts =
			[
				new AiAgentUsageAccount
				{
					Id = "team", Name = "Team", Plan = "Pro", Availability = AiAgentUsageAvailability.Available,
					UpdatedAt = _noon,
					Limits =
					[
						new AiAgentUsageLimit
						{
							Id = "week", Name = "Weekly", Kind = "com.example.weekly", Unit = "credits",
							Used = 1.5m, Limit = 10m, Window = TimeSpan.FromDays(7),
							ResetsAt = _noon.AddDays(2), Model = "large", SessionId = "s1"
						}
					]
				}
			]
		};
	}

	[Test]
	public async Task A_plugin_agent_is_a_provider_like_a_built_in_one()
	{
		var agent = Agent();
		var integration = await ConnectAsync(agent);

		var session = (await ((IAiAgentSessionProvider)integration).GetSessionsAsync(default)).Single();
		var request = (await ((IAiAgentInteractionProvider)integration).GetPendingRequestsAsync(default)).Single();
		var account = (await ((IAiAgentUsageProvider)integration).GetUsageAsync(default)).Single();

		Assert.Multiple(() =>
		{
			Assert.That(IntegrationCapabilityValidator.Validate(integration), Is.Empty);
			Assert.That(ProvidedCapabilityCatalog.For(integration).Select(capability => capability.Kind),
				Does.Contain(CapabilityKinds.AiAgentProvider));
			Assert.That(((IAiAgentProvider)integration).ProviderName, Is.EqualTo("Example Agent"));
			Assert.That(((IAiAgentProvider)integration).AccentColor, Is.EqualTo("#d97757"));
			Assert.That(session with { SupportedControls = [] },
				Is.EqualTo(agent.Sessions[0] with { SupportedControls = [] }));
			Assert.That(session.SupportedControls, Is.EqualTo(new[] { AiAgentSessionControl.Stop }));
			Assert.That(request with { Options = [] }, Is.EqualTo(agent.Requests[0] with { Options = [] }));
			Assert.That(request.Options, Is.EqualTo(agent.Requests[0].Options));
			Assert.That(account with { Limits = [] }, Is.EqualTo(agent.Accounts[0] with { Limits = [] }));
			Assert.That(account.Limits, Is.EqualTo(agent.Accounts[0].Limits));
		});
	}

	[Test]
	public async Task Answers_prompts_and_controls_reach_the_plugin_as_given()
	{
		var agent = Agent();
		agent.OnRespond = _ => Task.FromResult(AiAgentCommandResult.Rejected("Too late"));
		var integration = await ConnectAsync(agent);
		await ((IAiAgentSessionProvider)integration).GetSessionsAsync(default);
		await ((IAiAgentInteractionProvider)integration).GetPendingRequestsAsync(default);

		var answer = await ((IAiAgentInteractionProvider)integration).RespondAsync(new AiAgentResponse
			{
				RequestId = "r1", Kind = AiAgentResponseKind.Answer, SelectedOptionIds = ["a", "b"], Text = "both"
			},
			default);
		var control = (IAiAgentSessionControlProvider)integration;
		var prompt = await control.SendPromptAsync("s1", "Go on", default);
		var stop = await control.ControlSessionAsync("s1", AiAgentSessionControl.Stop, default);

		var received = agent.Responses.Single();
		Assert.Multiple(() =>
		{
			Assert.That((received.RequestId, received.Kind, received.Text),
				Is.EqualTo(("r1", AiAgentResponseKind.Answer, "both")));
			Assert.That(received.SelectedOptionIds, Is.EqualTo(new[] { "a", "b" }));
			Assert.That(answer, Is.EqualTo(AiAgentCommandResult.Rejected("Too late")));
			Assert.That(prompt.Status, Is.EqualTo(AiAgentCommandStatus.Accepted));
			Assert.That(stop.Status, Is.EqualTo(AiAgentCommandStatus.Accepted));
			Assert.That(agent.Prompts, Is.EqualTo(new[] { ("s1", "Go on") }));
			Assert.That(agent.Controls, Is.EqualTo(new[] { ("s1", AiAgentSessionControl.Stop) }));
		});
	}

	[Test]
	public async Task A_failed_read_reaches_the_host_as_a_failure_never_as_an_empty_list()
	{
		var agent = new TestAiAgentIntegration { ReadFailure = new HttpRequestException("password=hunter2") };
		var integration = await ConnectAsync(agent);

		var exception = await Assert.CatchAsync<RemoteCapabilityException>(async () =>
			await ((IAiAgentInteractionProvider)integration).GetPendingRequestsAsync(default));

		Assert.That(exception!.Message, Does.Not.Contain("hunter2"));
	}

	[Test]
	public async Task A_usage_only_plugin_offers_nothing_else()
	{
		await ConnectAsync(new TestAiUsageIntegration(new AiAgentUsageAccount { Id = "team", Name = "Team" }));
		using var host = new AgentHost(this);

		await host.Hub.RefreshAllAsync();

		var provider = host.Hub.Snapshot.Providers.Single();
		Assert.Multiple(() =>
		{
			Assert.That((provider.HasSessions, provider.HasInteractions, provider.HasUsage),
				Is.EqualTo((false, false, true)));
			Assert.That(host.Hub.Snapshot.Accounts.Single().Ref, Is.EqualTo($"{PluginId}::team"));
		});

		await Assert.CatchAsync<RemoteCapabilityException>(async () =>
			await InvokeRawAsync(CapabilityKinds.AiAgentProvider,
				ProviderCapabilityId.LocalId,
				CapabilityOperations.AiAgentProvider.Sessions));
	}

	[Test]
	public async Task An_unchanged_description_does_not_register_the_plugin_again()
	{
		var before = await ConnectAsync(Agent());

		await Registrar.ApplyStateUpdateAsync(PluginId, CapabilityKinds.AiAgentProvider);

		Assert.That(Current(), Is.SameAs(before));
	}

	[Test]
	public async Task A_new_accent_colour_reaches_the_host_without_a_reconnect()
	{
		var agent = Agent();
		await ConnectAsync(agent);

		agent.AccentColor = "#10a37f";
		await Registrar.ApplyStateUpdateAsync(PluginId, CapabilityKinds.AiAgentProvider);

		Assert.That(((IAiAgentProvider)Current()).AccentColor, Is.EqualTo("#10a37f"));
	}

	[Test]
	public async Task An_answer_the_plugin_failed_on_is_never_sent_twice()
	{
		var agent = Agent();
		agent.OnRespond = _ => throw new InvalidOperationException("broken after acting");
		await ConnectAsync(agent);
		using var host = new AgentHost(this);
		await host.Hub.RefreshAllAsync();
		var answer = new AiAgentAnswer(AiAgentResponseKind.Answer, ["a"]);

		var first = await host.Coordinator.RespondAsync(Guid.NewGuid(), $"{PluginId}::r1", answer);
		var second = await host.Coordinator.RespondAsync(Guid.NewGuid(), $"{PluginId}::r1", answer);

		Assert.Multiple(() =>
		{
			Assert.That(first.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(second.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(agent.Responses, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_lost_plugin_loses_its_requests_at_once_and_gets_them_back_when_it_is_registered_again()
	{
		await ConnectAsync(Agent());
		using var host = new AgentHost(this);
		await host.StartAsync();
		await WaitForAsync(() => host.Hub.Snapshot is { Requests.Count: 1, Sessions.Count: 1 },
			"The request was never read.");

		Disconnect();
		var lost = host.Hub.Snapshot;
		SessionRegistry.TryAttach(SessionId, Link, "contract-fixture");
		Mediator.Published.Clear();
		await Registrar.RegisterAsync(PluginId, CancellationToken.None);
		foreach (var notification in Mediator.Published.OfType<IntegrationStateChangedNotification>().ToList())
		{
			await host.StateChanged.Handle(notification, CancellationToken.None);
		}

		await WaitForAsync(() => host.Hub.Snapshot.Requests.Count == 1 && !host.Hub.Snapshot.Sessions[0].IsStale,
			"Nothing was read again after the plugin came back.");
		Assert.Multiple(() =>
		{
			Assert.That(lost.Requests, Is.Empty);
			Assert.That(lost.Sessions.Single().IsStale, Is.True);
		});
	}

	[Test]
	public async Task Disabling_the_plugin_removes_it_and_enabling_it_reads_it_again()
	{
		await ConnectAsync(Agent());
		using var host = new AgentHost(this);
		await host.StartAsync();
		await WaitForAsync(() => host.Hub.Snapshot is { Requests.Count: 1, Sessions.Count: 1 },
			"The request was never read.");

		IntegrationRegistry.SetEnabled(PluginId, false);
		var disabled = host.Hub.Snapshot;
		IntegrationRegistry.SetEnabled(PluginId, true);

		await WaitForAsync(() => host.Hub.Snapshot.Requests.Count == 1,
			"Nothing was read again after the plugin was enabled.");
		Assert.That(disabled.Providers.Count + disabled.Sessions.Count + disabled.Requests.Count, Is.Zero);
	}

	private IIntegration Current()
	{
		return IntegrationRegistry.Integrations.Single(candidate => candidate.Id == PluginId);
	}

	private sealed class AgentHost : IDisposable
	{
		private readonly AiAgentRegistry _registry;
		private readonly AiAgentSyncBackgroundService _service;

		public AgentHost(AiAgentContractTests fixture)
		{
			var logger = Serilog.Core.Logger.None;
			var signal = new AiAgentSyncSignal();
			var ledger = new AiAgentRequestLedger();
			_registry = new AiAgentRegistry(fixture.IntegrationRegistry, signal);
			Hub = new AiAgentHub(_registry, ledger, signal, TimeProvider.System, logger);
			Coordinator = new AiAgentCoordinator(Hub,
				_registry,
				ledger,
				new UnlockedHost(),
				new AllowingPolicy(),
				TimeProvider.System,
				logger);
			StateChanged = new AiAgentIntegrationStateChangedHandler(Hub, _registry);
			var readiness = new StartupReadiness();
			readiness.MarkCachesReady();
			readiness.MarkVariablesReady();
			_service = new AiAgentSyncBackgroundService(new StartedLifetime(),
				Hub,
				_registry,
				fixture.IntegrationRegistry,
				fixture.SessionRegistry,
				readiness,
				TimeProvider.System,
				logger);
		}

		public AiAgentHub Hub { get; }

		public AiAgentCoordinator Coordinator { get; }

		public AiAgentIntegrationStateChangedHandler StateChanged { get; }

		public Task StartAsync()
		{
			return _service.StartAsync(CancellationToken.None);
		}

		public void Dispose()
		{
			_service.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
			_service.Dispose();
			Coordinator.Dispose();
			Hub.Dispose();
			_registry.Dispose();
		}
	}

	private sealed class AllowingPolicy : IAiAgentCommandPolicy
	{
		public Task<bool> AllowsCommandsAsync(Guid widgetId, CancellationToken cancellationToken)
		{
			return Task.FromResult(true);
		}
	}

	private sealed class UnlockedHost : IHostLockState
	{
		public bool IsSupported => true;

		public bool IsLocked => false;
	}

	private sealed class StartedLifetime : IHostApplicationLifetime
	{
		public CancellationToken ApplicationStarted { get; } = new(true);

		public CancellationToken ApplicationStopping => CancellationToken.None;

		public CancellationToken ApplicationStopped => CancellationToken.None;

		public void StopApplication()
		{
		}
	}
}
