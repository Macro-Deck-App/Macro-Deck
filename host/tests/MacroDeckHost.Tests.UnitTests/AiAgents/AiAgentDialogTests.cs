using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Widgets.AiAgents;
using static MacroDeckHost.Tests.UnitTests.AiAgents.AiAgentTesting;
using static MacroDeckHost.Tests.UnitTests.Calendar.CalendarTree;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

[TestFixture]
public class AiAgentDialogTests
{
	private const string RequestRef = "app.a::r1";

	private static readonly string[] _answerKeys =
	[
		"approve", "deny", "option0", "submit", "send", "dismiss"
	];

	private FakeAiAgents _agent = null!;
	private AiAgentWorld _world = null!;

	[SetUp]
	public void SetUp()
	{
		_agent = new FakeAiAgents("app.a") { Requests = [Request("r1")] };
		_world = new AiAgentWorld(_agent);
	}

	[TearDown]
	public void TearDown()
	{
		_world.Dispose();
	}

	private static IEnumerable<TestCaseData> Kinds()
	{
		yield return Case(Request("r1"), "approve", "deny");
		yield return Case(Request("r1", AiAgentRequestKind.Confirmation), "approve", "deny");
		yield return Case(Request("r1", AiAgentRequestKind.Approval, "once"), "option0");
		yield return Case(Request("r1", AiAgentRequestKind.SingleChoice, "a"), "option0");
		yield return Case(Request("r1", AiAgentRequestKind.MultipleChoice, "a"), "option0", "submit");
		yield return Case(Request("r1", AiAgentRequestKind.Text) with { IsDismissible = true }, "send", "dismiss");
		yield return Case(Request("r1", (AiAgentRequestKind)99) with { IsDismissible = true });

		static TestCaseData Case(AiAgentRequest request, params string[] offered)
		{
			return new TestCaseData(request, offered)
				.SetArgDisplayNames($"{request.Kind}, {request.Options.Count} options");
		}
	}

	[TestCaseSource(nameof(Kinds))]
	public async Task A_request_offers_exactly_the_answers_its_kind_takes(AiAgentRequest request, string[] offered)
	{
		_agent.Requests = [request];
		await _world.SyncAsync();

		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		Assert.That(Offered(dialog), Is.EquivalentTo(offered));
	}

	[TestCase("approve", AiAgentResponseKind.Approve)]
	[TestCase("deny", AiAgentResponseKind.Deny)]
	public async Task A_decision_reaches_the_provider_and_every_other_open_dialog(
		string key,
		AiAgentResponseKind expected)
	{
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);
		await using var other = await _world.OpenRequestAsync(RequestRef);

		Press(dialog, key);
		await WaitForTextAsync(dialog, Resolve(Strings.Result.Answered()));

		Assert.Multiple(() =>
		{
			Assert.That(_agent.Responses.Select(response => (response.RequestId, response.Kind)),
				Is.EqualTo(new[] { ("r1", expected) }));
			Assert.That(Offered(dialog), Is.Empty);
			Assert.That(Offered(other), Is.Empty);
			Assert.That(Texts(other.BuildTree().Root), Does.Contain(Resolve(Strings.Dialog.RequestGone())));
		});
	}

	[Test]
	public async Task A_press_that_arrives_after_the_request_changed_never_answers_another_request()
	{
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);
		var approve = Get(dialog.BuildTree().Root, "approve").Id;

		_agent.Requests = [Request("r2")];
		await _world.SyncAsync();
		await using var next = await _world.OpenRequestAsync("app.a::r2");
		PressAs(dialog, approve);
		PressAs(next, approve);
		await Task.Delay(100);

		Assert.Multiple(() =>
		{
			Assert.That(_agent.Responses, Is.Empty);
			Assert.That(Texts(dialog.BuildTree().Root), Does.Contain(Resolve(Strings.Dialog.RequestGone())));
			Assert.That(Offered(dialog), Is.Empty, "the dialog does not move on to the next request");
			Assert.That(Offered(next), Is.EquivalentTo(new[] { "approve", "deny" }));
		});
	}

	[Test]
	public async Task Several_options_are_collected_and_sent_together()
	{
		_agent.Requests =
		[
			Request("r1", AiAgentRequestKind.MultipleChoice, "a", "b", "c") with { MinSelections = 1 }
		];
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		Press(dialog, "option0");
		Press(dialog, "option1");
		Press(dialog, "option2");
		Press(dialog, "option1");
		Press(dialog, "submit");
		await WaitForTextAsync(dialog, Resolve(Strings.Result.Answered()));

		Assert.That(_agent.Responses.Single().SelectedOptionIds, Is.EqualTo(new[] { "a", "c" }));
	}

	[Test]
	public async Task A_selected_option_looks_different_from_one_that_is_not()
	{
		_agent.Requests = [Request("r1", AiAgentRequestKind.MultipleChoice, "a", "b")];
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		Press(dialog, "option0");

		var root = dialog.BuildTree().Root;
		Assert.That(FaceOf("option0"), Is.Not.EqualTo(FaceOf("option1")));

		string? FaceOf(string key)
		{
			return Get(root, key).Properties[UiComponentProperties.Background].GetString();
		}
	}

	[Test]
	public async Task A_typed_answer_survives_a_refresh_and_is_sent_as_typed()
	{
		_agent.Requests = [Request("r1", AiAgentRequestKind.Text)];
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);
		var field = Get(dialog.BuildTree().Root, "input.text");

		Type(dialog, field, "Use the blue one");
		_agent.Sessions = [Session("new")];
		await _world.SyncAsync();
		var after = Get(dialog.BuildTree().Root, "input.text");
		Press(dialog, "send");
		await WaitForTextAsync(dialog, Resolve(Strings.Result.Answered()));

		Assert.That(after.Id, Is.EqualTo(field.Id), "the field is not replaced while the user types");
		Assert.That(_agent.Responses.Single().Text, Is.EqualTo("Use the blue one"));
	}

	[Test]
	public async Task Closing_the_dialog_does_not_take_back_an_answer_already_given()
	{
		var release = new TaskCompletionSource<AiAgentCommandResult>();
		_agent.Reply = () => release.Task;
		await _world.SyncAsync();
		var dialog = await _world.OpenRequestAsync(RequestRef);

		Press(dialog, "approve");
		await _world.PumpUntilAsync(() => _agent.Responses.Count == 1, "The answer never reached the provider.");
		await dialog.DisposeAsync();
		release.SetResult(AiAgentCommandResult.Accepted);

		await _world.PumpUntilAsync(() => _world.Hub.Snapshot.Requests.Count == 0,
			"The answer was not applied after the dialog closed.");
	}

	[Test]
	public async Task A_refused_answer_shows_the_reason_and_offers_the_answers_again()
	{
		_agent.Reply = () => Task.FromResult(AiAgentCommandResult.Rejected("The agent is busy"));
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		Press(dialog, "approve");
		await WaitForTextAsync(dialog, "The agent is busy");

		Assert.That(Offered(dialog), Is.EquivalentTo(new[] { "approve", "deny" }));
	}

	[Test]
	public async Task A_refused_answer_gives_way_to_the_request_being_gone()
	{
		_agent.Reply = () => Task.FromResult(AiAgentCommandResult.Rejected("The agent is busy"));
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);
		Press(dialog, "approve");
		await WaitForTextAsync(dialog, "The agent is busy");

		_agent.Requests = [];
		await _world.SyncAsync();

		Assert.That(Texts(dialog.BuildTree().Root), Does.Contain(Resolve(Strings.Dialog.RequestGone())));
		Assert.That(Texts(dialog.BuildTree().Root), Does.Not.Contain("The agent is busy"));
	}

	[Test]
	public async Task An_answer_that_may_have_arrived_stays_said_after_the_provider_dropped()
	{
		_agent.Reply = () => throw new InvalidOperationException("connection lost");
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);
		Press(dialog, "approve");
		await WaitForTextAsync(dialog, Resolve(Strings.Result.Unconfirmed()));

		_world.Hub.Withdraw("app.a");
		await _world.PumpAsync(Task.CompletedTask);

		Assert.That(Texts(dialog.BuildTree().Root), Does.Contain(Resolve(Strings.Result.Unconfirmed())));
		Assert.That(Texts(dialog.BuildTree().Root), Does.Not.Contain(Resolve(Strings.Dialog.RequestGone())));
	}

	[Test]
	public async Task A_request_that_cannot_be_read_is_not_connected_rather_than_gone()
	{
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		_world.Hub.Withdraw("app.a");
		await WaitForTextAsync(dialog, Resolve(Strings.Disconnected()));

		Assert.That(Texts(dialog.BuildTree().Root), Does.Not.Contain(Resolve(Strings.Dialog.RequestGone())));
	}

	[Test]
	public async Task The_close_button_can_be_pressed_and_closes_the_dialog()
	{
		_agent.Requests = [];
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		var close = Get(dialog.BuildTree().Root, "close");

		Assert.That(close.Properties[UiComponentProperties.Events].GetRawText(), Does.Contain(UiComponentEvents.Press));
		Assert.That(close.Properties, Does.ContainKey(UiComponentProperties.Answer));
	}

	[Test]
	public async Task A_shortened_request_says_so()
	{
		_agent.Requests = [Request("r1") with { IsTruncated = true }];
		await _world.SyncAsync();

		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		Assert.That(Texts(dialog.BuildTree().Root), Does.Contain(Resolve(Strings.Dialog.Truncated())));
	}

	[Test]
	public async Task A_view_only_widget_shows_the_request_and_the_session_without_anything_to_act_on()
	{
		_agent.Sessions =
		[
			Session("s1") with { AcceptsPrompts = true, SupportedControls = [AiAgentSessionControl.Stop] }
		];
		await _world.SyncAsync();
		var viewOnly = _world.Widgets.Add(AiAgentWidgetTypes.Overview, new { allowAnswers = false });

		await using var request = await _world.OpenRequestAsync(RequestRef, viewOnly);
		await using var session
			= await _world.OpenDialogAsync(AiAgentDialogs.SessionViewId, "app.a::s1", viewOnly);

		Assert.Multiple(() =>
		{
			Assert.That(Offered(request), Is.Empty);
			Assert.That(Texts(request.BuildTree().Root), Does.Contain("Request r1"));
			Assert.That(Texts(request.BuildTree().Root), Does.Contain(Resolve(Strings.Dialog.ViewOnly())));
			Assert.That(Offered(session), Is.Empty);
			Assert.That(Find(session.BuildTree().Root, "Stop"), Is.Null);
			Assert.That(Texts(session.BuildTree().Root), Does.Contain("Session s1"));
		});
	}

	[Test]
	public async Task Turning_the_switch_off_stops_a_dialog_that_is_already_open()
	{
		await _world.SyncAsync();
		await using var dialog = await _world.OpenRequestAsync(RequestRef);

		_world.Widgets.Set(_world.WidgetId, AiAgentWidgetTypes.Overview, new { allowAnswers = false });
		Press(dialog, "approve");
		await _world.PumpUntilAsync(() => Offered(dialog).Count == 0
				&& !Texts(dialog.BuildTree().Root).Contains(Resolve(Strings.Dialog.Sending())),
			"The dialog still offers answers.");

		Assert.That(_agent.Responses, Is.Empty);
	}

	[Test]
	public async Task The_session_dialog_offers_only_what_the_session_supports()
	{
		_agent.Sessions =
		[
			Session("plain"),
			Session("full") with
			{
				AcceptsPrompts = true,
				SupportedControls = [AiAgentSessionControl.Pause, AiAgentSessionControl.Stop]
			}
		];
		await _world.SyncAsync();
		await using var plain = await _world.OpenDialogAsync(AiAgentDialogs.SessionViewId, "app.a::plain");
		await using var full = await _world.OpenDialogAsync(AiAgentDialogs.SessionViewId, "app.a::full");

		Press(full, "Pause");
		await WaitForTextAsync(full, Resolve(Strings.Result.Controlled()));
		Type(full, Get(full.BuildTree().Root, "prompt.text"), "Go on");
		Press(full, "send");
		await WaitForTextAsync(full, Resolve(Strings.Result.Prompted()));

		Assert.Multiple(() =>
		{
			Assert.That(Offered(plain), Is.Empty);
			Assert.That(Find(plain.BuildTree().Root, "controls"), Is.Null);
			Assert.That(Find(full.BuildTree().Root, "Resume"), Is.Null);
			Assert.That(_agent.Commands, Is.EqualTo(new[] { "full:Pause", "full:Go on" }));
		});
	}

	private static List<string> Offered(IUiSession session)
	{
		var root = session.BuildTree().Root;
		return [.. _answerKeys.Where(key => Find(root, key) is { } node && IsInteractive(node))];
	}

	private static void Press(IUiSession session, string key)
	{
		PressAs(session, Get(session.BuildTree().Root, key).Id);
	}

	private Task WaitForTextAsync(IUiSession session, string text)
	{
		return _world.PumpUntilAsync(() => Texts(session.BuildTree().Root).Contains(text),
			$"The dialog never showed '{text}'.");
	}
}
