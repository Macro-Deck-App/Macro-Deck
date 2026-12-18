using System.Text;
using System.Text.Json;
using MacroDeck.Plugin.Hosting.Capabilities;
using MacroDeck.Plugin.Hosting.Capabilities.AiAgents;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Tests.UnitTests.Support;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Testing;
using MacroDeck.Sdk;
using MacroDeck.Sdk.AiAgents;
using Microsoft.Extensions.DependencyInjection;
using Operations = MacroDeck.Plugin.Protocol.Capabilities.CapabilityOperations.AiAgentProvider;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class AiAgentCapabilityHandlerTests
{
	private static readonly DateTimeOffset _now = new(2026, 12, 17, 9, 0, 0, TimeSpan.FromHours(1));

	private static ServiceProvider _services = null!;

	[OneTimeSetUp]
	public static void OneTimeSetUp()
	{
		_services = new ServiceCollection().BuildServiceProvider();
	}

	[OneTimeTearDown]
	public static void OneTimeTearDown()
	{
		_services.Dispose();
	}

	[Test]
	public void A_provider_of_any_kind_declares_one_capability_and_a_plugin_without_one_declares_nothing()
	{
		using var full = Handler(new TestAiAgentIntegration());
		using var usageOnly = Handler(new TestAiUsageIntegration());
		using var none = Handler(new TestIntegration(new TestAction("do-something")));

		var expected = new[] { (CapabilityKinds.AiAgentProvider, ProviderCapabilityId.LocalId) };
		Assert.Multiple(() =>
		{
			Assert.That(full.DeclareCapabilities().Select(entry => (entry.Kind, entry.LocalId)), Is.EqualTo(expected));
			Assert.That(usageOnly.DeclareCapabilities().Select(entry => (entry.Kind, entry.LocalId)),
				Is.EqualTo(expected));
			Assert.That(none.DeclareCapabilities(), Is.Empty);
		});
	}

	[Test]
	public async Task A_usage_only_provider_describes_only_usage_and_supports_no_other_operation()
	{
		using var handler = Handler(new TestAiUsageIntegration());

		var described = await InvokeAsync<AiAgentDescribePayload>(handler, Operations.Describe);

		Assert.That(described.Features, Is.EqualTo(new[] { AiAgentFeatures.Usage }));
		Assert.That(described.ProviderName, Is.EqualTo(TestMetadata.Default.Name));
		foreach (var operation in new[]
			{
				Operations.Sessions, Operations.Requests, Operations.Respond, Operations.Prompt, Operations.Control
			})
		{
			var result = await handler.InvokeAsync(Invocation(operation), CancellationToken.None);
			Assert.That(result.Error!.Code, Is.EqualTo(ProtocolErrorCodes.CapabilityUnsupported), operation);
		}
	}

	[Test]
	public async Task Sessions_are_ordered_by_latest_activity_cut_to_the_limit_and_marked_as_truncated()
	{
		var provider = new TestAiAgentIntegration
		{
			Sessions =
			[
				.. Enumerable.Range(0, ProtocolLimits.MaxAiAgentSessions + 1)
					.Select(index => Session($"s{index}") with { LastActivityAt = _now.AddMinutes(index) })
			]
		};
		using var handler = Handler(provider);

		var result = await InvokeAsync<AiAgentSessionsResult>(handler, Operations.Sessions);

		Assert.Multiple(() =>
		{
			Assert.That(result.Sessions, Has.Count.EqualTo(ProtocolLimits.MaxAiAgentSessions));
			Assert.That(result.Sessions[0].Id, Is.EqualTo($"s{ProtocolLimits.MaxAiAgentSessions}"));
			Assert.That(result.Sessions.Select(session => session.Id), Does.Not.Contain("s0"));
			Assert.That(result.Truncated, Is.True);
		});
	}

	[Test]
	public async Task A_shortened_request_says_so_and_an_unshortened_one_does_not()
	{
		var provider = new TestAiAgentIntegration
		{
			Requests =
			[
				Request("whole") with { Message = "rm -rf build" },
				Request("cut-message") with
				{
					Message = new string('m', ProtocolLimits.MaxAiAgentRequestMessageLength + 1)
				},
				Request("cut-options") with
				{
					Kind = AiAgentRequestKind.SingleChoice,
					Options =
					[
						.. Enumerable.Range(0, ProtocolLimits.MaxAiAgentRequestOptions + 1)
							.Select(index => new AiAgentRequestOption { Id = $"o{index}", Label = "Option" })
					]
				},
				Request("cut-by-provider") with { IsTruncated = true }
			]
		};
		using var handler = Handler(provider);

		var result = await InvokeAsync<AiAgentRequestsResult>(handler, Operations.Requests);

		Assert.That(result.Requests.ToDictionary(request => request.Id, request => request.IsTruncated),
			Is.EqualTo(new Dictionary<string, bool>
			{
				["whole"] = false, ["cut-message"] = true, ["cut-options"] = true, ["cut-by-provider"] = true
			}));
	}

	[Test]
	public async Task A_requests_reply_over_the_byte_budget_keeps_the_oldest_and_says_that_some_are_missing()
	{
		var provider = new TestAiAgentIntegration
		{
			Requests =
			[
				.. Enumerable.Range(0, ProtocolLimits.MaxAiAgentRequests)
					.Select(index => Request($"r{index:D2}") with
					{
						CreatedAt = _now.AddMinutes(index),
						Message = new string('漢', ProtocolLimits.MaxAiAgentRequestMessageLength)
					})
			]
		};
		using var handler = Handler(provider);

		var raw = await handler.InvokeAsync(Invocation(Operations.Requests), CancellationToken.None);
		var result = raw.Data!.Value.Deserialize<AiAgentRequestsResult>(PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(Encoding.UTF8.GetByteCount(raw.Data!.Value.GetRawText()),
				Is.LessThanOrEqualTo(ProtocolLimits.MaxAiAgentReplyBytes));
			Assert.That(result.Truncated, Is.True);
			Assert.That(result.Requests, Is.Not.Empty);
			Assert.That(result.Requests[0].Id, Is.EqualTo("r00"));
		});
	}

	[Test]
	public async Task An_answer_reaches_the_provider_that_asked()
	{
		var first = new TestAiAgentIntegration { Requests = [Request("shared"), Request("first")] };
		var second = new TestAiAgentIntegration { Requests = [Request("shared"), Request("second")] };
		using var handler = Handler(first, second);
		var listed = await InvokeAsync<AiAgentRequestsResult>(handler, Operations.Requests);

		await RespondAsync(handler, "second", "Deny");
		await RespondAsync(handler, "shared", "Approve");

		Assert.Multiple(() =>
		{
			Assert.That(listed.Requests.Select(request => request.Id),
				Is.EqualTo(new[] { "shared", "first", "second" }));
			Assert.That(first.Responses.Select(response => (response.RequestId, response.Kind)),
				Is.EqualTo(new[] { ("shared", AiAgentResponseKind.Approve) }));
			Assert.That(second.Responses.Select(response => (response.RequestId, response.Kind)),
				Is.EqualTo(new[] { ("second", AiAgentResponseKind.Deny) }));
		});
	}

	[TestCase("Unknown")]
	[TestCase("approve")]
	[TestCase("1")]
	[TestCase("AlwaysApprove")]
	public async Task An_answer_of_an_unknown_kind_is_refused_and_never_reaches_the_provider(string kind)
	{
		var provider = new TestAiAgentIntegration { Requests = [Request("r1")] };
		using var handler = Handler(provider);
		await InvokeAsync<AiAgentRequestsResult>(handler, Operations.Requests);

		var result = await handler.InvokeAsync(
			Invocation(Operations.Respond, new AiAgentRespondArguments { RequestId = "r1", Kind = kind }),
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Error!.Code, Is.EqualTo(ProtocolErrorCodes.InvalidPayload));
			Assert.That(provider.Responses, Is.Empty);
		});
	}

	[Test]
	public async Task A_second_answer_while_the_first_still_runs_is_refused_and_not_reported_as_settled()
	{
		var release = new TaskCompletionSource<AiAgentCommandResult>();
		var provider = new TestAiAgentIntegration
		{
			Requests = [Request("r1")],
			OnRespond = _ => release.Task
		};
		using var handler = Handler(provider);
		await InvokeAsync<AiAgentRequestsResult>(handler, Operations.Requests);

		var first = RespondAsync(handler, "r1", "Approve");
		var second = await handler.InvokeAsync(
			Invocation(Operations.Respond, new AiAgentRespondArguments { RequestId = "r1", Kind = "Deny" }),
			CancellationToken.None);
		release.SetResult(AiAgentCommandResult.Accepted);

		Assert.That(second.Error!.Code, Is.EqualTo(ProtocolErrorCodes.InternalError));
		Assert.That((await first).Status, Is.EqualTo("Accepted"));
		Assert.That(provider.Responses, Has.Count.EqualTo(1));
	}

	[Test]
	public async Task Prompts_and_controls_reach_the_provider_of_the_session()
	{
		var first = new TestAiAgentIntegration { Sessions = [Session("a")] };
		var second = new TestAiAgentIntegration { Sessions = [Session("b")] };
		using var handler = Handler(first, second);
		await InvokeAsync<AiAgentSessionsResult>(handler, Operations.Sessions);

		var prompt = await InvokeAsync<AiAgentCommandResultDto>(handler,
			Operations.Prompt,
			new AiAgentPromptArguments { SessionId = "b", Prompt = "Go on" });
		var control = await InvokeAsync<AiAgentCommandResultDto>(handler,
			Operations.Control,
			new AiAgentControlArguments { SessionId = "a", Control = "Pause" });
		var unknownSession = await InvokeAsync<AiAgentCommandResultDto>(handler,
			Operations.Control,
			new AiAgentControlArguments { SessionId = "gone", Control = "Stop" });
		var unknownControl = await handler.InvokeAsync(
			Invocation(Operations.Control, new AiAgentControlArguments { SessionId = "a", Control = "Delete" }),
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(prompt.Status, Is.EqualTo("Accepted"));
			Assert.That(control.Status, Is.EqualTo("Accepted"));
			Assert.That(second.Prompts, Is.EqualTo(new[] { ("b", "Go on") }));
			Assert.That(first.Prompts, Is.Empty);
			Assert.That(first.Controls, Is.EqualTo(new[] { ("a", AiAgentSessionControl.Pause) }));
			Assert.That(unknownSession.Status, Is.EqualTo("Rejected"));
			Assert.That(unknownControl.Error!.Code, Is.EqualTo(ProtocolErrorCodes.InvalidPayload));
		});
	}

	[Test]
	public async Task A_prompt_over_the_limit_is_refused_instead_of_cut()
	{
		var provider = new TestAiAgentIntegration { Sessions = [Session("a")] };
		using var handler = Handler(provider);
		await InvokeAsync<AiAgentSessionsResult>(handler, Operations.Sessions);

		var result = await handler.InvokeAsync(Invocation(Operations.Prompt,
				new AiAgentPromptArguments
				{
					SessionId = "a",
					Prompt = new string('p', ProtocolLimits.MaxAiAgentInputLength + 1)
				}),
			CancellationToken.None);

		Assert.That(result.Error!.Code, Is.EqualTo(ProtocolErrorCodes.InvalidPayload));
		Assert.That(provider.Prompts, Is.Empty);
	}

	[Test]
	public void A_burst_of_changes_reaches_the_host_as_one_state_update_per_section()
	{
		var provider = new TestAiAgentIntegration();
		var notifier = new RecordingCatalogNotifier();
		var time = new ManualTimeProvider(_now);
		using var handler = new AiAgentCapabilityHandler([provider], TestMetadata.Default, notifier, time);

		provider.RaiseChanged(AiAgentDataSection.Requests);
		provider.RaiseChanged(AiAgentDataSection.Requests);
		provider.RaiseChanged(AiAgentDataSection.Usage);
		provider.RaiseChanged();

		Assert.That(notifier.Updates, Is.Empty, "a change is held back while more may follow");

		time.Advance(TimeSpan.FromMilliseconds(250));

		Assert.That(notifier.Updates,
			Is.EquivalentTo(new (string, string?)[]
			{
				(CapabilityKinds.AiAgentProvider, "requests"),
				(CapabilityKinds.AiAgentProvider, "usage"),
				(CapabilityKinds.AiAgentProvider, null)
			}));
	}

	[Test]
	public void Disposing_the_handler_unsubscribes_and_drops_changes_still_waiting()
	{
		var provider = new TestAiAgentIntegration();
		var notifier = new RecordingCatalogNotifier();
		var time = new ManualTimeProvider(_now);
		var handler = new AiAgentCapabilityHandler([provider], TestMetadata.Default, notifier, time);

		provider.RaiseChanged(AiAgentDataSection.Sessions);
		handler.Dispose();
		time.Advance(TimeSpan.FromSeconds(1));

		Assert.Multiple(() =>
		{
			Assert.That(provider.HasChangedSubscribers, Is.False);
			Assert.That(notifier.Updates, Is.Empty);
		});
	}

	private static AiAgentSession Session(string id)
	{
		return new AiAgentSession { Id = id, Title = id, Status = AiAgentSessionStatus.Running };
	}

	private static AiAgentRequest Request(string id)
	{
		return new AiAgentRequest { Id = id, Kind = AiAgentRequestKind.Approval, Title = "Run a command?" };
	}

	private static AiAgentCapabilityHandler Handler(params IPluginIntegration[] integrations)
	{
		return new AiAgentCapabilityHandler(integrations, TestMetadata.Default);
	}

	private static Task<AiAgentCommandResultDto> RespondAsync(
		AiAgentCapabilityHandler handler,
		string requestId,
		string kind)
	{
		return InvokeAsync<AiAgentCommandResultDto>(handler,
			Operations.Respond,
			new AiAgentRespondArguments { RequestId = requestId, Kind = kind });
	}

	private static CapabilityInvocation Invocation(string operation, object? arguments = null)
	{
		return new CapabilityInvocation
		{
			Kind = CapabilityKinds.AiAgentProvider,
			LocalId = ProviderCapabilityId.LocalId,
			Operation = operation,
			Arguments = arguments is null
				? null
				: JsonSerializer.SerializeToElement(arguments, PluginProtocolJson.Options),
			CorrelationId = "correlation",
			Services = _services
		};
	}

	private static async Task<T> InvokeAsync<T>(
		AiAgentCapabilityHandler handler,
		string operation,
		object? arguments = null)
	{
		var result = await handler.InvokeAsync(Invocation(operation, arguments), CancellationToken.None);

		Assert.That(result.IsFailure, Is.False, result.Error?.Message);
		return result.Data!.Value.Deserialize<T>(PluginProtocolJson.Options)!;
	}

	private sealed class RecordingCatalogNotifier : IPluginCatalogNotifier
	{
		public List<(string Kind, string? LocalId)> Updates { get; } = [];

		public void CatalogChanged(string kind, string? localId = null, string? reason = null)
		{
			Updates.Add((kind, localId));
		}
	}
}
