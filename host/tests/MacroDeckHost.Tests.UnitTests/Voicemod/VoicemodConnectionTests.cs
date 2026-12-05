using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.Protocol;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

[TestFixture]
internal sealed class VoicemodConnectionTests
{
	internal const string Png
		= "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5"
		+ "ErkJggg==";

	// Shaped like Voicemod's getMemes reference example; its table spells the field Filename.
	internal const string Memes =
		$$$"""
		   {"actionType":"getMemes","actionObject":{"listOfMemes":[
		     {"Name":"Airhorn","FileName":"78","Type":"PlayRestart","Image":"{{{Png}}}"},
		     {"Name":"No picture","Filename":"79","Type":"PlayRestart","Image":""},
		     {"Name":"No file name","Type":"PlayRestart","Image":""}]}}
		   """;

	internal const string Voices =
		"""
		{"actionType":"getVoices","actionID":null,"actionObject":{"voices":[
		  {"id":"nofx","friendlyName":"Clean","enabled":true},
		  {"id":"cave","friendlyName":"Cave","enabled":true},
		  {"id":"locked","friendlyName":"Locked","enabled":false}],"currentVoice":"cave"}}
		""";

	private readonly List<FakeVoicemodClient> _clients = [];
	private int _soundsChanged;

	private FakeVoicemodClient Client => _clients[^1];

	[SetUp]
	public void SetUp()
	{
		_clients.Clear();
		_soundsChanged = 0;
	}

	[Test]
	public async Task Connecting_asks_for_voices_sounds_and_every_switch_state()
	{
		using var connection = await StartAsync();

		await FakeVoicemodClient.WaitForAsync(() => Client.Sent.Count >= 7, "the initial requests");
		Assert.That(Client.SentActions,
			Is.SupersetOf(new[]
			{
				"getVoices", "getCurrentVoice", "getMemes", "getVoiceChangerStatus", "getHearMyselfStatus",
				"getBackgroundEffectStatus", "getMuteMicStatus"
			}));
		Assert.That(Client.ClientKey, Is.EqualTo("key"));
	}

	[Test]
	public async Task Disabled_voices_are_skipped_and_sounds_are_known_by_their_file_name()
	{
		using var connection = await StartAsync();

		Client.Push(Voices);
		Client.Push(Memes);

		var state = connection.State;
		Assert.Multiple(() =>
		{
			Assert.That(state.Voices.Select(voice => voice.Id), Is.EqualTo(new[] { "nofx", "cave" }));
			Assert.That(state.CurrentVoice?.Name, Is.EqualTo("Cave"));
			Assert.That(state.Sounds.Select(sound => sound.Id), Is.EqualTo(new[] { "78", "79" }));
			Assert.That(state.Sounds.Select(sound => sound.Name), Is.EqualTo(new[] { "Airhorn", "No picture" }));
		});
	}

	[Test]
	public async Task A_voice_change_from_voicemod_updates_the_current_voice()
	{
		using var connection = await StartAsync();
		Client.Push(Voices);

		Client.Push("""{"actionType":"voiceChangedEvent","actionId":"x","actionObject":{"voiceID":"nofx"}}""");

		Assert.That(connection.State.CurrentVoice?.Name, Is.EqualTo("Clean"));
	}

	[Test]
	public async Task Status_replies_arrive_under_the_toggle_name_and_events_flip_the_state()
	{
		using var connection = await StartAsync();

		Client.Push("""{"actionType":"toggleVoiceChanger","actionID":null,"actionObject":{"value":true}}""");
		Client.Push("""{"actionType":"toggleMuteMic","actionObject":{"value":false}}""");
		Client.Push("""{"actionType":"hearMySelfEnabledEvent","actionObject":{}}""");
		Client.Push("""{"actionType":"voiceChangerDisabledEvent","actionObject":{}}""");

		var state = connection.State;
		Assert.Multiple(() =>
		{
			Assert.That(state.VoiceChanger, Is.False);
			Assert.That(state.MicMuted, Is.False);
			Assert.That(state.HearMyself, Is.True);
			Assert.That(state.Background, Is.Null);
		});
	}

	[Test]
	public async Task Turning_on_a_switch_that_is_already_on_sends_nothing()
	{
		using var connection = await StartAsync();
		Client.Push("""{"actionType":"toggleBackground","actionObject":{"value":true}}""");
		var before = Client.Sent.Count;

		var outcome = await connection.SetToggleAsync(VoicemodToggle.Background, true, CancellationToken.None);

		Assert.That(outcome, Is.EqualTo(VoicemodToggleOutcome.Done));
		Assert.That(Client.Sent.Count, Is.EqualTo(before));
	}

	[Test]
	public async Task Turning_off_a_switch_that_is_on_toggles_it_once()
	{
		using var connection = await StartAsync();
		Client.Push("""{"actionType":"toggleVoiceChanger","actionObject":{"value":true}}""");

		var outcome = await connection.SetToggleAsync(VoicemodToggle.VoiceChanger, false, CancellationToken.None);

		Assert.That(outcome, Is.EqualTo(VoicemodToggleOutcome.Done));
		Assert.That(Client.SentActions.Count(action => action == "toggleVoiceChanger"), Is.EqualTo(1));
	}

	[Test]
	public async Task Two_overlapping_turn_on_presses_switch_it_on_once()
	{
		using var connection = await StartAsync(TimeSpan.FromSeconds(5));
		Client.Push("""{"actionType":"toggleVoiceChanger","actionObject":{"value":false}}""");

		var first = connection.SetToggleAsync(VoicemodToggle.VoiceChanger, true, CancellationToken.None);
		var second = connection.SetToggleAsync(VoicemodToggle.VoiceChanger, true, CancellationToken.None);
		await FakeVoicemodClient.WaitForAsync(() => Client.SentActions.Contains("toggleVoiceChanger"), "the toggle");
		Client.Push("""{"actionType":"voiceChangerEnabledEvent","actionObject":{}}""");
		await Task.WhenAll(first, second);

		Assert.Multiple(() =>
		{
			Assert.That(Client.SentActions.Count(action => action == "toggleVoiceChanger"), Is.EqualTo(1));
			Assert.That(connection.State.VoiceChanger, Is.True);
		});
	}

	[Test]
	public async Task A_switch_with_an_unknown_state_asks_first_and_never_toggles_blind()
	{
		using var connection = await StartAsync();
		var askedBefore = Client.SentActions.Count(action => action == "getMuteMicStatus");

		var outcome = await connection.SetToggleAsync(VoicemodToggle.MicMuted, true, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(VoicemodToggleOutcome.StateUnknown));
			Assert.That(Client.SentActions.Count(action => action == "getMuteMicStatus"), Is.EqualTo(askedBefore + 1));
			Assert.That(Client.SentActions, Does.Not.Contain("toggleMuteMic"));
		});
	}

	[Test]
	public async Task A_switch_with_an_unknown_state_acts_once_voicemod_answers()
	{
		using var connection = await StartAsync(TimeSpan.FromSeconds(5));

		var outcome = connection.SetToggleAsync(VoicemodToggle.MicMuted, true, CancellationToken.None);
		await FakeVoicemodClient.WaitForAsync(()
				=> Client.SentActions.Count(action => action == "getMuteMicStatus") >= 2,
			"the status request");
		Client.Push("""{"actionType":"toggleMute","actionObject":{"value":false}}""");

		Assert.That(await outcome, Is.EqualTo(VoicemodToggleOutcome.Done));
		Assert.That(Client.SentActions, Does.Contain("toggleMuteMic"));
	}

	[Test]
	public async Task A_sounds_picture_comes_with_the_sound_list_without_another_request()
	{
		using var connection = await StartAsync();
		var sentBefore = Client.Sent.Count;

		Client.Push(Memes);

		var airhorn = connection.State.FindSound("78")!;
		Assert.Multiple(() =>
		{
			Assert.That(airhorn.Icon?.MediaType, Is.EqualTo("image/png"));
			Assert.That(airhorn.Icon?.Data, Is.EqualTo(Convert.FromBase64String(Png)));
			Assert.That(airhorn.Icon?.Version, Is.Not.Empty);
			Assert.That(connection.State.FindSound("79")!.Icon, Is.Null);
			Assert.That(_soundsChanged, Is.EqualTo(1));
			Assert.That(Client.Sent.Count, Is.EqualTo(sentBefore));
		});
	}

	[Test]
	public async Task A_sound_picture_in_an_unknown_format_shows_no_icon()
	{
		using var connection = await StartAsync();

		Client.Push(Memes.Replace(Png, "AAECAwQF"));

		Assert.That(connection.State.FindSound("78")!.Icon, Is.Null);
	}

	[Test]
	public async Task Refreshing_the_catalog_picks_up_a_sound_added_in_voicemod()
	{
		using var connection = await StartAsync();
		Client.Push(Memes);

		var refresh = connection.RefreshCatalogAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		await FakeVoicemodClient.WaitForAsync(()
				=> Client.SentActions.Count(action => action == "getMemes") >= 2,
			"the refresh request");
		Client.Push(Voices);
		Client.Push(Memes.Replace("\"Filename\":\"79\"", "\"Filename\":\"99\""));
		var state = await refresh;

		Assert.That(state.FindSound("99"), Is.Not.Null);
	}

	[Test]
	public async Task A_rejected_key_stops_reconnecting_and_asks_for_setup()
	{
		using var connection = new VoicemodConnection(() =>
			{
				var client = new FakeVoicemodClient { ConnectException = new VoicemodAuthenticationException(401) };
				_clients.Add(client);
				return client;
			},
			"key",
			reconnectDelay: TimeSpan.FromMilliseconds(10));

		connection.Start();
		await FakeVoicemodClient.WaitForAsync(() => connection.NeedsAuthentication, "the authentication failure");
		await Task.Delay(100);

		Assert.That(_clients, Has.Count.EqualTo(1));
		Assert.That(connection.IsConnected, Is.False);
	}

	[Test]
	public async Task A_dropped_connection_reconnects_with_a_fresh_client()
	{
		using var connection = await StartAsync();
		var first = Client;

		first.Drop();
		await FakeVoicemodClient.WaitForAsync(() => _clients.Count == 2 && connection.IsConnected, "the reconnect");

		Assert.That(first.Disposed, Is.True);
	}

	private async Task<VoicemodConnection> StartAsync(TimeSpan? statusTimeout = null)
	{
		var connection = new VoicemodConnection(() =>
			{
				var client = new FakeVoicemodClient();
				_clients.Add(client);
				return client;
			},
			"key",
			onSoundsChanged: () => Interlocked.Increment(ref _soundsChanged),
			reconnectDelay: TimeSpan.FromMilliseconds(10),
			statusTimeout: statusTimeout ?? TimeSpan.FromMilliseconds(100));
		connection.Start();
		await FakeVoicemodClient.WaitForAsync(() => connection.IsConnected, "the connection");
		await FakeVoicemodClient.WaitForAsync(() => Client.Sent.Count >= 7, "the initial requests");
		return connection;
	}
}
