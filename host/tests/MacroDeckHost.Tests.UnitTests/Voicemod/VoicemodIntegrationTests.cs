using System.Text.RegularExpressions;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Issues;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Voicemod;
using MacroDeckHost.Integrations.Voicemod.Actions;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Integrations.Voicemod.Variables;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

[TestFixture]
internal sealed class VoicemodIntegrationTests
{
	private static readonly Regex _stateId = new("^[a-z0-9][a-z0-9_-]{0,63}$");

	private readonly List<FakeVoicemodClient> _clients = [];
	private FakeVoicemodContext _context = null!;
	private VoicemodIntegration _integration = null!;
	private Exception? _connectException;

	private FakeVoicemodClient Client => _clients[^1];

	[SetUp]
	public void SetUp()
	{
		_clients.Clear();
		_connectException = null;
		_context = new FakeVoicemodContext();
		_integration = new VoicemodIntegration(() =>
			{
				var client = new FakeVoicemodClient { ConnectException = _connectException };
				_clients.Add(client);
				return client;
			},
			TimeSpan.FromMilliseconds(10));
	}

	[TearDown]
	public void TearDown()
	{
		_integration.Dispose();
	}

	[Test]
	public async Task Without_an_api_key_nothing_connects()
	{
		await _integration.InitializeAsync(_context);

		Assert.That(_clients, Is.Empty);
		Assert.That((await _integration.ReadAsync("voicemod-is-connected")).Value, Is.EqualTo(false));
	}

	[Test]
	public async Task A_rejected_key_raises_an_issue_that_reopens_the_setup()
	{
		_connectException = new VoicemodAuthenticationException(401);
		_context.Configure("bad");

		await _integration.InitializeAsync(_context);
		await FakeVoicemodClient.WaitForAsync(() => _integration.Connection?.NeedsAuthentication == true, "auth");
		var issues = await _integration.GetIssuesAsync();
		var resolution = await _integration.ResolveIssueAsync(issues[0].Id);

		Assert.That(issues.Select(issue => issue.Id), Is.EqualTo(new[] { VoicemodIntegration.AuthenticationIssueId }));
		Assert.That(resolution.FollowUp, Is.EqualTo(IssueResolutionFollowUp.StartConfigFlow));
	}

	[Test]
	public async Task Variables_follow_the_voicemod_state()
	{
		await ConnectAsync();
		Client.Push(VoicemodConnectionTests.Voices);
		Client.Push("""{"actionType":"toggleMuteMic","actionObject":{"value":true}}""");

		await Assert.MultipleAsync(async () =>
		{
			Assert.That((await _integration.ReadAsync("voicemod-is-connected")).Value, Is.EqualTo(true));
			Assert.That((await _integration.ReadAsync("voicemod-current-voice")).Value, Is.EqualTo("Cave"));
			Assert.That((await _integration.ReadAsync("voicemod-microphone-muted")).Value, Is.EqualTo(true));
			Assert.That(await _integration.ReadAsync(VoicemodVariables.VoiceChanger),
				Is.EqualTo(VariableReading.Unavailable));
			Assert.That(_context.VariableRefreshes, Is.GreaterThan(0));
		});
	}

	[Test]
	public async Task Play_sound_plays_the_file_name_voicemod_listed()
	{
		await ConnectAsync();
		Client.Push(VoicemodConnectionTests.Memes);

		var result = await Execute(VoicemodActions.PlaySoundId, new Dictionary<string, object> { ["sound"] = "78" });

		var played = Client.Sent.Single(message => message.Action == "playMeme").Payload!;
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(played["FileName"], Is.EqualTo("78"));
			Assert.That(played["IsKeyDown"], Is.EqualTo(true));
		});
	}

	[Test]
	public async Task Select_voice_loads_the_chosen_voice()
	{
		await ConnectAsync();

		await Execute(VoicemodActions.SelectVoiceId, new Dictionary<string, object> { ["voice"] = "cave" });

		Assert.That(Client.Sent.Single(message => message.Action == "loadVoice").Payload!["voiceID"],
			Is.EqualTo("cave"));
	}

	[Test]
	public async Task Actions_fail_with_not_connected_while_voicemod_is_closed()
	{
		_context.Configure("key");
		_connectException = new VoicemodUnavailableException("closed");
		await _integration.InitializeAsync(_context);

		var result = await Execute(VoicemodActions.StopAllSoundsId, new Dictionary<string, object>());

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.NotConnected));
	}

	[Test]
	public async Task A_sound_button_takes_the_sound_name_and_a_new_sound_gets_a_new_state()
	{
		await ConnectAsync();
		Client.Push(VoicemodConnectionTests.Memes);
		var action = (IStateProviderActionDefinition)Action(VoicemodActions.PlaySoundId);

		var airhorn = await action.GetActionStateAsync(new Dictionary<string, object?> { ["sound"] = "78" }, default);
		var other = await action.GetActionStateAsync(new Dictionary<string, object?> { ["sound"] = "79" }, default);

		Assert.Multiple(() =>
		{
			Assert.That(airhorn!.States.Single().Label.ToString(), Is.EqualTo("Airhorn"));
			Assert.That(airhorn.ActiveStateId, Is.EqualTo(airhorn.States.Single().Id));
			Assert.That(other!.States.Single().Id, Is.Not.EqualTo(airhorn.States.Single().Id));
			Assert.That(_stateId.IsMatch(airhorn.States.Single().Id), Is.True);
		});
	}

	[Test]
	public void State_ids_stay_valid_for_long_and_odd_item_ids()
	{
		var id = VoicemodStateIds.For("sound", "Ünïcödé Sound ID " + new string('x', 200));
		var lookalike = VoicemodStateIds.For("sound", "unicode-sound");

		Assert.That(_stateId.IsMatch(id), Is.True, id);
		Assert.That(VoicemodStateIds.For("sound", "A B"), Is.Not.EqualTo(VoicemodStateIds.For("sound", "a-b")));
		Assert.That(_stateId.IsMatch(lookalike), Is.True);
	}

	[Test]
	public async Task A_voice_button_is_active_while_its_voice_is_loaded()
	{
		await ConnectAsync();
		Client.Push(VoicemodConnectionTests.Voices);
		var action = (IStateProviderActionDefinition)Action(VoicemodActions.SelectVoiceId);

		var cave = await action.GetActionStateAsync(new Dictionary<string, object?> { ["voice"] = "cave" }, default);
		var clean = await action.GetActionStateAsync(new Dictionary<string, object?> { ["voice"] = "nofx" }, default);

		Assert.That(cave!.ActiveStateId, Does.StartWith("active-"));
		Assert.That(clean!.ActiveStateId, Does.StartWith("inactive-"));
	}

	[Test]
	public async Task A_switch_button_shows_unavailable_until_voicemod_reports_it()
	{
		await ConnectAsync();
		var action = (IStateProviderActionDefinition)Action("voice-changer");

		var unknown = await action.GetActionStateAsync(new Dictionary<string, object?>(), default);
		Client.Push("""{"actionType":"voiceChangerEnabledEvent","actionObject":{}}""");
		var on = await action.GetActionStateAsync(new Dictionary<string, object?>(), default);

		Assert.That(unknown!.ActiveStateId, Is.EqualTo("unavailable"));
		Assert.That(on!.ActiveStateId, Is.EqualTo("on"));
	}

	[Test]
	public async Task A_sound_button_shows_the_picture_that_came_with_the_sound_list()
	{
		await ConnectAsync();
		var action = (IIconProviderActionDefinition)Action(VoicemodActions.PlaySoundId);
		var parameters = new Dictionary<string, object?> { ["sound"] = "78" };

		var before = await action.GetActionIconAsync(parameters, default);
		Client.Push(VoicemodConnectionTests.Memes);
		var after = await action.GetActionIconAsync(parameters, default);
		var content = await action.GetActionIconContentAsync(parameters, after!.Version, default);
		var withoutPicture = await action.GetActionIconAsync(new Dictionary<string, object?> { ["sound"] = "79" },
			default);

		Assert.Multiple(() =>
		{
			Assert.That(before, Is.Null);
			Assert.That(_context.InvalidatedActions, Is.EqualTo(new[] { VoicemodActions.PlaySoundId }));
			Assert.That(after.MediaType, Is.EqualTo("image/png"));
			Assert.That(after.NoIcon, Is.False);
			Assert.That(content!.MediaType, Is.EqualTo("image/png"));
			Assert.That(content.Data, Is.EqualTo(Convert.FromBase64String(VoicemodConnectionTests.Png)));
			Assert.That(withoutPicture, Is.Null);
		});
	}

	[Test]
	public async Task The_sound_picker_lists_the_sound_names()
	{
		await ConnectAsync();
		Client.Push(VoicemodConnectionTests.Voices);
		Client.Push(VoicemodConnectionTests.Memes);
		var action = (IDynamicOptionsActionDefinition)Action(VoicemodActions.PlaySoundId);

		var options = await action.GetDynamicOptionsAsync(new DynamicOptionsContext
				{ ParameterName = "sound", CurrentParameters = new Dictionary<string, object?>() },
			default);

		Assert.That(options.Options.Select(option => option.Label.ToString()),
			Is.EqualTo(new[] { "Airhorn", "No picture" }));
	}

	private async Task ConnectAsync()
	{
		_context.Configure("key");
		await _integration.InitializeAsync(_context);
		await FakeVoicemodClient.WaitForAsync(() => _integration.Connection?.IsConnected == true, "the connection");
		await FakeVoicemodClient.WaitForAsync(() => Client.Sent.Count >= 7, "the initial requests");
	}

	private IActionDefinition Action(string id)
	{
		return _integration.Actions.Single(action => action.Id == id);
	}

	private Task<ActionResult> Execute(string id, Dictionary<string, object> parameters)
	{
		return Action(id).CreateExecutor().ExecuteAsync(new ActionExecutionContext { Parameters = parameters });
	}
}
