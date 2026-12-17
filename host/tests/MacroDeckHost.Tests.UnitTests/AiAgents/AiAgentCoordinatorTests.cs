using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Plugins.Capabilities;
using static MacroDeckHost.Tests.UnitTests.AiAgents.AiAgentTesting;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

[TestFixture]
public class AiAgentCoordinatorTests
{
	private const string RequestRef = "app.a::r1";

	private const string SessionRef = "app.a::s1";

	private FakeAiAgents _agent = null!;
	private AiAgentWorld _world = null!;

	[SetUp]
	public async Task SetUp()
	{
		_agent = new FakeAiAgents("app.a")
		{
			Sessions =
			[
				Session("s1") with
				{
					AcceptsPrompts = true, SupportedControls = [AiAgentSessionControl.Pause]
				}
			],
			Requests = [Request("r1")]
		};
		_world = new AiAgentWorld(_agent);
		await _world.SyncAsync();
	}

	[TearDown]
	public void TearDown()
	{
		_world.Dispose();
	}

	[Test]
	public async Task Two_simultaneous_answers_reach_the_provider_once()
	{
		var release = new TaskCompletionSource<AiAgentCommandResult>();
		_agent.Reply = () => release.Task;

		var answers = await Task.WhenAll(Enumerable.Range(0, 8)
			.Select(index => Task.Run(() =>
			{
				var answer = _world.RespondAsync(RequestRef,
					index % 2 == 0 ? AiAgentResponseKind.Approve : AiAgentResponseKind.Deny);
				return Task.WhenAny(answer, Task.Delay(200)).ContinueWith(_ => answer);
			})));
		release.SetResult(AiAgentCommandResult.Accepted);
		var outcomes = (await Task.WhenAll(answers)).Select(report => report.Outcome).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(_agent.Responses, Has.Count.EqualTo(1));
			Assert.That(outcomes.Count(outcome => outcome == AiAgentCommandOutcome.Accepted), Is.EqualTo(1));
			Assert.That(outcomes.Count(outcome => outcome == AiAgentCommandOutcome.InProgress), Is.EqualTo(7));
		});
	}

	[TestCase(AiAgentCommandStatus.Accepted, AiAgentCommandOutcome.Accepted)]
	[TestCase(AiAgentCommandStatus.NoLongerPending, AiAgentCommandOutcome.NoLongerPending)]
	public async Task A_settled_request_stays_gone_even_while_the_provider_still_lists_it(
		AiAgentCommandStatus status,
		AiAgentCommandOutcome expected)
	{
		_agent.Reply = () => Task.FromResult(new AiAgentCommandResult(status));

		var report = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);
		await _world.SyncAsync();
		var again = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Deny);

		Assert.Multiple(() =>
		{
			Assert.That(report.Outcome, Is.EqualTo(expected));
			Assert.That(_world.Hub.Snapshot.Requests, Is.Empty);
			Assert.That(again.Outcome, Is.EqualTo(AiAgentCommandOutcome.NoLongerPending));
			Assert.That(_agent.Responses, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_rejected_answer_shows_its_reason_and_can_be_given_again()
	{
		_agent.Reply = () => Task.FromResult(AiAgentCommandResult.Rejected("Not allowed"));

		var report = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);

		Assert.Multiple(() =>
		{
			Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.Rejected));
			Assert.That(report.Message.Literal, Is.EqualTo("Not allowed"));
			Assert.That(_world.Hub.Snapshot.FindRequest(RequestRef)!.IsAnswerable, Is.True);
		});
	}

	[TestCase(ProtocolErrorCodes.RateLimited)]
	[TestCase(ProtocolErrorCodes.PayloadTooLarge)]
	[TestCase(ProtocolErrorCodes.InvalidPayload)]
	[TestCase(ProtocolErrorCodes.CapabilityUnsupported)]
	public async Task An_answer_refused_before_the_plugin_acted_on_it_can_be_given_again(string code)
	{
		_agent.Reply = () => throw RemoteCapabilityException.CreateNonRetryable(code, "refused");

		var report = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);

		Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.Rejected));
		Assert.That(_world.Hub.Snapshot.FindRequest(RequestRef)!.IsAnswerable, Is.True);
	}

	private static IEnumerable<TestCaseData> AmbiguousFailures()
	{
		yield return new TestCaseData(new InvalidOperationException("broken")).SetArgDisplayNames("exception");
		yield return new TestCaseData(new OperationCanceledException()).SetArgDisplayNames("cancelled");

		foreach (var code in new[]
			{
				ProtocolErrorCodes.InternalError, ProtocolErrorCodes.CapabilityUnavailable,
				ProtocolErrorCodes.Cancelled, ProtocolErrorCodes.Timeout
			})
		{
			yield return new TestCaseData(RemoteCapabilityException.CreateRetryable(code, "unknown"))
				.SetArgDisplayNames(code);
		}
	}

	[TestCaseSource(nameof(AmbiguousFailures))]
	public async Task An_answer_with_an_unknown_outcome_blocks_the_request_until_the_provider_lists_it_again(
		Exception failure)
	{
		_agent.Reply = () => Task.FromException<AiAgentCommandResult>(failure);

		var report = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);
		var blocked = _world.Hub.Snapshot.FindRequest(RequestRef)!;
		var again = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);
		var sent = _agent.Responses.Count;
		await _world.SyncAsync();

		Assert.Multiple(() =>
		{
			Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(blocked.IsAnswerable, Is.False);
			Assert.That(again.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(sent, Is.EqualTo(1));
			Assert.That(_world.Hub.Snapshot.FindRequest(RequestRef)!.IsAnswerable, Is.True);
		});
	}

	[Test]
	public async Task An_unconfirmed_request_the_provider_no_longer_lists_is_gone_for_good()
	{
		_agent.Reply = () => throw new InvalidOperationException("broken");
		await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);
		var requests = _agent.Requests;

		_agent.Requests = [];
		await _world.SyncAsync();
		_agent.Requests = requests;
		await _world.SyncAsync();

		Assert.That(_world.Hub.Snapshot.Requests, Is.Empty);
	}

	[Test]
	public async Task Neither_a_read_nor_a_reconnect_releases_a_request_while_its_answer_is_still_under_way()
	{
		var release = new TaskCompletionSource<AiAgentCommandResult>();
		_agent.Reply = () => release.Task;
		var answer = _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);
		await _world.PumpUntilAsync(() => _agent.Responses.Count == 1, "The answer never reached the provider.");
		_world.Time.Advance(AiAgentCoordinator.CommandTimeout);
		var report = await answer;

		var reconnected = new FakeAiAgents("app.a") { Sessions = _agent.Sessions, Requests = _agent.Requests };
		_world.Hub.Withdraw("app.a");
		await _world.Integrations.UnregisterAsync("app.a");
		await _world.Integrations.RegisterAsync(reconnected);
		await _world.SyncAsync();
		var pending = _world.Hub.Snapshot.FindRequest(RequestRef)!;
		var again = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Deny);

		release.SetResult(AiAgentCommandResult.Accepted);
		await _world.PumpUntilAsync(() => _world.Hub.Snapshot.Requests.Count == 0,
			"The answer that arrived late was not applied.");

		Assert.Multiple(() =>
		{
			Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(pending.State, Is.EqualTo(AiAgentRequestState.Unconfirmed));
			Assert.That(again.Outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
			Assert.That(reconnected.Responses, Is.Empty);
		});
	}

	[Test]
	public async Task An_expired_request_is_never_answered()
	{
		_agent.Requests = [Request("r1") with { ExpiresAt = Noon.AddMinutes(1) }];
		await _world.SyncAsync();

		_world.Time.Now = Noon.AddMinutes(1);
		var report = await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve);

		Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.NoLongerPending));
		Assert.That(_agent.Responses, Is.Empty);
	}

	[Test]
	public async Task A_locked_computer_refuses_every_command()
	{
		_world.Lock.IsLocked = true;

		Assert.That(await EveryCommandAsync(), Is.All.EqualTo(AiAgentCommandOutcome.HostLocked));
		Assert.That(_agent.Responses.Count + _agent.Commands.Count, Is.Zero);
	}

	[Test]
	public async Task A_widget_that_is_view_only_of_another_type_or_deleted_refuses_every_command()
	{
		_world.Widgets.Set(_world.WidgetId, AiAgentWidgetTypes.Session, new { allowAnswers = false });
		var viewOnly = await EveryCommandAsync();
		_world.Widgets.Set(_world.WidgetId, AiAgentWidgetTypes.Usage, new { });
		var usage = await EveryCommandAsync();
		_world.Widgets.Remove(_world.WidgetId);
		var deleted = await EveryCommandAsync();

		Assert.Multiple(() =>
		{
			Assert.That(viewOnly, Is.All.EqualTo(AiAgentCommandOutcome.TurnedOff));
			Assert.That(usage, Is.All.EqualTo(AiAgentCommandOutcome.TurnedOff));
			Assert.That(deleted, Is.All.EqualTo(AiAgentCommandOutcome.TurnedOff));
			Assert.That(_agent.Responses.Count + _agent.Commands.Count, Is.Zero);
		});
	}

	private static IEnumerable<TestCaseData> AnswersThatDoNotFit()
	{
		var multiple = Request("r1", AiAgentRequestKind.MultipleChoice, "a", "b", "c") with
		{
			MinSelections = 1, MaxSelections = 2
		};
		var text = Request("r1", AiAgentRequestKind.Text);

		yield return Case("approve_ignoring_offered_options",
			Request("r1", AiAgentRequestKind.Approval, "once"),
			new AiAgentAnswer(AiAgentResponseKind.Approve));
		yield return Case("approve_a_choice",
			Request("r1", AiAgentRequestKind.SingleChoice, "a"),
			new AiAgentAnswer(AiAgentResponseKind.Approve));
		yield return Case("option_not_offered",
			Request("r1", AiAgentRequestKind.SingleChoice, "a"),
			new AiAgentAnswer(AiAgentResponseKind.Answer, ["z"]));
		yield return Case("two_of_a_single_choice",
			Request("r1", AiAgentRequestKind.SingleChoice, "a", "b"),
			new AiAgentAnswer(AiAgentResponseKind.Answer, ["a", "b"]));
		yield return Case("too_few", multiple, new AiAgentAnswer(AiAgentResponseKind.Answer, []));
		yield return Case("too_many", multiple, new AiAgentAnswer(AiAgentResponseKind.Answer, ["a", "b", "c"]));
		yield return Case("same_option_twice", multiple, new AiAgentAnswer(AiAgentResponseKind.Answer, ["a", "a"]));
		yield return Case("blank_text", text, new AiAgentAnswer(AiAgentResponseKind.Answer, null, "  "));
		yield return Case("text_too_long",
			text,
			new AiAgentAnswer(AiAgentResponseKind.Answer, null, new string('t', 8001)));
		yield return Case("dismiss_not_offered", text, new AiAgentAnswer(AiAgentResponseKind.Dismiss));
		yield return Case("unknown_kind",
			Request("r1", AiAgentRequestKind.Unknown) with { IsDismissible = true },
			new AiAgentAnswer(AiAgentResponseKind.Dismiss));

		static TestCaseData Case(string name, AiAgentRequest request, AiAgentAnswer answer)
		{
			return new TestCaseData(request, answer).SetArgDisplayNames(name);
		}
	}

	[TestCaseSource(nameof(AnswersThatDoNotFit))]
	public async Task An_answer_the_request_does_not_offer_is_not_sent(AiAgentRequest request, object answer)
	{
		_agent.Requests = [request];
		await _world.SyncAsync();

		var report = await _world.Coordinator.RespondAsync(_world.WidgetId, RequestRef, (AiAgentAnswer)answer);

		Assert.Multiple(() =>
		{
			Assert.That(report.Outcome, Is.EqualTo(AiAgentCommandOutcome.Invalid));
			Assert.That(_agent.Responses, Is.Empty);
			Assert.That(_world.Hub.Snapshot.Requests, Has.Count.EqualTo(1), "it stays open");
		});
	}

	[Test]
	public async Task Prompts_and_controls_go_only_to_sessions_that_offer_them()
	{
		_agent.Sessions = [.. _agent.Sessions, Session("readonly")];
		await _world.SyncAsync();

		var prompt = await PromptAsync(SessionRef);
		var pause = await ControlAsync(SessionRef, AiAgentSessionControl.Pause);
		var stop = await ControlAsync(SessionRef, AiAgentSessionControl.Stop);
		var readOnly = await PromptAsync("app.a::readonly");
		_world.Hub.Withdraw("app.a");
		var disconnected = await PromptAsync(SessionRef);

		Assert.Multiple(() =>
		{
			Assert.That(prompt, Is.EqualTo(AiAgentCommandOutcome.Accepted));
			Assert.That(pause, Is.EqualTo(AiAgentCommandOutcome.Accepted));
			Assert.That(stop, Is.EqualTo(AiAgentCommandOutcome.Unavailable));
			Assert.That(readOnly, Is.EqualTo(AiAgentCommandOutcome.Unavailable));
			Assert.That(disconnected, Is.EqualTo(AiAgentCommandOutcome.Unavailable));
			Assert.That(_agent.Commands, Is.EqualTo(new[] { "s1:Go on", "s1:Pause" }));
		});
	}

	[Test]
	public async Task A_prompt_with_an_unknown_outcome_is_reported_and_not_sent_again()
	{
		_agent.Reply = () => throw new InvalidOperationException("broken");

		var outcome = await PromptAsync(SessionRef);
		await _world.SyncAsync();

		Assert.That(outcome, Is.EqualTo(AiAgentCommandOutcome.Unconfirmed));
		Assert.That(_agent.Commands, Has.Count.EqualTo(1));
	}

	private async Task<AiAgentCommandOutcome[]> EveryCommandAsync()
	{
		return
		[
			(await _world.RespondAsync(RequestRef, AiAgentResponseKind.Approve)).Outcome,
			await PromptAsync(SessionRef),
			await ControlAsync(SessionRef, AiAgentSessionControl.Pause)
		];
	}

	private async Task<AiAgentCommandOutcome> PromptAsync(string sessionRef)
	{
		return (await _world.Coordinator.SendPromptAsync(_world.WidgetId, sessionRef, "Go on")).Outcome;
	}

	private async Task<AiAgentCommandOutcome> ControlAsync(string sessionRef, AiAgentSessionControl control)
	{
		return (await _world.Coordinator.ControlSessionAsync(_world.WidgetId, sessionRef, control)).Outcome;
	}
}
