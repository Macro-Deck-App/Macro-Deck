using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A47AiAgentTestClientTests
{
	[Test]
	public async Task The_harness_and_the_wire_answer_every_ai_agent_operation_alike()
	{
		await using var harness = PluginTestHarness.Create(builder =>
			builder.RegisterIntegration(_ => new AgentIntegration()));
		await using var host = await MacroDeckTestHost.StartAsync();
		await using var plugin = await host.HostAsync(MacroDeckPlugin.CreatePlugin()
			.RegisterIntegration(_ => new AgentIntegration()));
		var session = await host.WaitForSessionAsync();

		var answer = new AiAgentRespondArguments { RequestId = "r1", Kind = nameof(AiAgentResponseKind.Approve) };
		var prompt = new AiAgentPromptArguments { SessionId = "s1", Prompt = "Go on" };
		var control = new AiAgentControlArguments
		{
			SessionId = "s1",
			Control = nameof(AiAgentSessionControl.Stop)
		};

		await AssertSameOutcome(harness.AiAgents.DescribeAsync(), session.AiAgents.DescribeAsync());
		await AssertSameOutcome(harness.AiAgents.GetSessionsAsync(), session.AiAgents.GetSessionsAsync());
		await AssertSameOutcome(harness.AiAgents.GetRequestsAsync(), session.AiAgents.GetRequestsAsync());
		await AssertSameOutcome(harness.AiAgents.GetUsageAsync(), session.AiAgents.GetUsageAsync());
		await AssertSameOutcome(harness.AiAgents.RespondAsync(answer), session.AiAgents.RespondAsync(answer));
		await AssertSameOutcome(harness.AiAgents.SendPromptAsync(prompt), session.AiAgents.SendPromptAsync(prompt));
		await AssertSameOutcome(harness.AiAgents.ControlSessionAsync(control),
			session.AiAgents.ControlSessionAsync(control));
	}

	[Test]
	public async Task Raising_changed_in_a_plugin_sends_the_host_a_state_update_naming_the_section()
	{
		var integration = new AgentIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		await using var plugin = await host.HostAsync(MacroDeckPlugin.CreatePlugin()
			.RegisterIntegration(_ => integration));
		await host.WaitForSessionAsync();

		integration.RaiseChanged(AiAgentDataSection.Requests);

		Assert.That((await NextStateUpdateAsync(host)).LocalId, Is.EqualTo(AiAgentSections.Requests));
	}

	private static async Task<StateUpdatePayload> NextStateUpdateAsync(MacroDeckTestHost host)
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		while (true)
		{
			var update = host.Messages.OfType(MessageTypes.StateUpdate)
				.Select(message
					=> message.Envelope.Payload!.Value.Deserialize<StateUpdatePayload>(PluginProtocolJson.Options)!)
				.FirstOrDefault(payload => payload.Kind == CapabilityKinds.AiAgentProvider);
			if (update is not null)
			{
				return update;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
		}
	}

	private static async Task AssertSameOutcome(
		Task<CapabilityInvocationOutcome> viaHarness,
		Task<CapabilityInvocationOutcome> viaHost)
	{
		var harnessOutcome = await viaHarness;
		var hostOutcome = await viaHost;

		Assert.Multiple(() =>
		{
			Assert.That(harnessOutcome.Succeeded, Is.True, harnessOutcome.Error?.Message);
			Assert.That(hostOutcome.Succeeded, Is.True, hostOutcome.Error?.Message);
			Assert.That(JsonNode.DeepEquals(JsonNode.Parse(harnessOutcome.Data!.Value.GetRawText()),
					JsonNode.Parse(hostOutcome.Data!.Value.GetRawText())),
				Is.True);
		});
	}

	private sealed class AgentIntegration : IPluginIntegration, IAiAgentSessionControlProvider,
		IAiAgentInteractionProvider, IAiAgentUsageProvider
	{
		public Task<IReadOnlyList<AiAgentRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentRequest>>([
				new AiAgentRequest { Id = "r1", Kind = AiAgentRequestKind.Approval, Title = "Run the tests?" }
			]);
		}

		public Task<AiAgentCommandResult> RespondAsync(AiAgentResponse response, CancellationToken cancellationToken)
		{
			return Task.FromResult(AiAgentCommandResult.Accepted);
		}

		public event EventHandler<AiAgentChangedEventArgs>? Changed;

		public Task<AiAgentCommandResult> SendPromptAsync(
			string sessionId,
			string prompt,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(AiAgentCommandResult.Accepted);
		}

		public Task<AiAgentCommandResult> ControlSessionAsync(
			string sessionId,
			AiAgentSessionControl control,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(AiAgentCommandResult.Rejected("Not now"));
		}

		public Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentSession>>([
				new AiAgentSession
				{
					Id = "s1",
					Title = "Fix the login page",
					Status = AiAgentSessionStatus.Running,
					AcceptsPrompts = true,
					SupportedControls = [AiAgentSessionControl.Stop]
				}
			]);
		}

		public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentUsageAccount>>([
				new AiAgentUsageAccount
				{
					Id = "personal",
					Name = "Personal",
					Limits = [new AiAgentUsageLimit { Id = "week", Name = "Weekly limit", UsedPercent = 40 }]
				}
			]);
		}

		public IReadOnlyList<IActionDefinition> Actions { get; } = [];

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}

		public void RaiseChanged(AiAgentDataSection section)
		{
			Changed?.Invoke(this, new AiAgentChangedEventArgs(section));
		}
	}
}
