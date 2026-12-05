using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.Protocol;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

[TestFixture]
internal sealed class VoicemodConnectionTests
{
	internal const string Png
		= "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5"
		+ "ErkJggg==";

	internal const string Soundboards =
		"""
		{"actionType":"getAllSoundboard","actionObject":{"soundboards":[
		  {"id":"b1","name":"Memes","enabled":true,"sounds":[
		    {"id":"s1","name":"Airhorn","enabled":true,"bitmapChecksum":"AA-BB"},
		    {"id":"s2","name":"No picture","enabled":true,"bitmapChecksum":""},
		    {"id":"s3","name":"Locked","enabled":false,"bitmapChecksum":"CC"}]},
		  {"id":"b2","name":"Disabled board","enabled":false,"sounds":[{"id":"s4","name":"Hidden","enabled":true}]}]}}
		""";

	internal const string Voices =
		"""
		{"actionType":"getVoices","actionID":null,"actionObject":{"voices":[
		  {"id":"nofx","friendlyName":"Clean","enabled":true},
		  {"id":"cave","friendlyName":"Cave","enabled":true},
		  {"id":"locked","friendlyName":"Locked","enabled":false}],"currentVoice":"cave"}}
		""";

	private readonly List<FakeVoicemodClient> _clients = [];
	private int _iconReady;

	private FakeVoicemodClient Client => _clients[^1];

	[SetUp]
	public void SetUp()
	{
		_clients.Clear();
		_iconReady = 0;
	}

	internal static string Bitmap(string memeId, string base64)
	{
		var result = $$"""{"default":"{{base64}}"}""";
		return $$"""{"actionType":"getBitmap","actionObject":{"memeId":"{{memeId}}","result":""" + result + "}}";
	}

	[Test]
	public async Task Connecting_asks_for_voices_sounds_and_every_switch_state()
	{
		using var connection = await StartAsync();

		await FakeVoicemodClient.WaitForAsync(() => Client.Sent.Count >= 7, "the initial requests");
		Assert.That(Client.SentActions,
			Is.SupersetOf(new[]
			{
				"getVoices", "getCurrentVoice", "getAllSoundboard", "getVoiceChangerStatus", "getHearMyselfStatus",
				"getBackgroundEffectStatus", "getMuteMicStatus"
			}));
		Assert.That(Client.ClientKey, Is.EqualTo("key"));
	}

	[Test]
	public async Task Voices_and_sounds_skip_disabled_entries()
	{
		using var connection = await StartAsync();

		Client.Push(Voices);
		Client.Push(Soundboards);

		var state = connection.State;
		Assert.Multiple(() =>
		{
			Assert.That(state.Voices.Select(voice => voice.Id), Is.EqualTo(new[] { "nofx", "cave" }));
			Assert.That(state.CurrentVoice?.Name, Is.EqualTo("Cave"));
			Assert.That(state.Sounds.Select(sound => sound.Id), Is.EqualTo(new[] { "s1", "s2" }));
			Assert.That(state.Sounds[0].Soundboard, Is.EqualTo("Memes"));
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
	public async Task A_missing_sound_picture_is_requested_once_and_reported_when_it_arrives()
	{
		using var connection = await StartAsync();
		Client.Push(Soundboards);
		var sound = connection.State.FindSound("s1")!;

		var first = connection.TryGetIcon(sound);
		var second = connection.TryGetIcon(sound);
		Client.Push(Bitmap("s1", Png));
		var icon = connection.TryGetIcon(sound);

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.Null);
			Assert.That(second, Is.Null);
			Assert.That(Client.SentActions.Count(action => action == "getBitmap"), Is.EqualTo(1));
			Assert.That(_iconReady, Is.EqualTo(1));
			Assert.That(icon?.MediaType, Is.EqualTo("image/png"));
			Assert.That(icon?.Version, Is.Not.Empty);
		});
	}

	[Test]
	public async Task A_sound_picture_in_an_unknown_format_shows_no_icon_and_is_not_requested_again()
	{
		using var connection = await StartAsync();
		Client.Push(Soundboards);
		var sound = connection.State.FindSound("s1")!;

		connection.TryGetIcon(sound);
		Client.Push(Bitmap("s1", "AAECAwQF"));
		var icon = connection.TryGetIcon(sound);

		Assert.Multiple(() =>
		{
			Assert.That(icon, Is.Null);
			Assert.That(_iconReady, Is.Zero);
			Assert.That(Client.SentActions.Count(action => action == "getBitmap"), Is.EqualTo(1));
		});
	}

	[Test]
	public async Task A_sound_without_a_picture_is_never_requested()
	{
		using var connection = await StartAsync();
		Client.Push(Soundboards);

		var icon = connection.TryGetIcon(connection.State.FindSound("s2")!);

		Assert.That(icon, Is.Null);
		Assert.That(Client.SentActions, Does.Not.Contain("getBitmap"));
	}

	[Test]
	public async Task Refreshing_the_catalog_picks_up_a_sound_added_in_voicemod()
	{
		using var connection = await StartAsync();
		Client.Push(Soundboards);

		var refresh = connection.RefreshCatalogAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		await FakeVoicemodClient.WaitForAsync(()
				=> Client.SentActions.Count(action => action == "getAllSoundboard") >= 2,
			"the refresh request");
		Client.Push(Voices);
		Client.Push(Soundboards.Replace("\"id\":\"s2\"", "\"id\":\"s9\""));
		var state = await refresh;

		Assert.That(state.FindSound("s9"), Is.Not.Null);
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
			onIconReady: () => Interlocked.Increment(ref _iconReady),
			reconnectDelay: TimeSpan.FromMilliseconds(10),
			statusTimeout: statusTimeout ?? TimeSpan.FromMilliseconds(100));
		connection.Start();
		await FakeVoicemodClient.WaitForAsync(() => connection.IsConnected, "the connection");
		await FakeVoicemodClient.WaitForAsync(() => Client.Sent.Count >= 7, "the initial requests");
		return connection;
	}
}
