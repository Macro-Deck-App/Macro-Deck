using System.Net.WebSockets;
using System.Text.Json;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

[TestFixture]
internal sealed class VoicemodClientTests
{
	private const string Authorized =
		"""{"action":"registerClient","id":null,"payload":{"status":{"code":200,"description":"Authorized"}}}""";

	private WebSocketPair _pair = null!;

	[SetUp]
	public async Task SetUp()
	{
		_pair = await WebSocketPair.CreateAsync();
	}

	[TearDown]
	public void TearDown()
	{
		_pair.Dispose();
	}

	[Test]
	public async Task Connecting_registers_the_api_key_first_and_waits_for_the_authorisation()
	{
		using var client = CreateClient([59129]);

		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		var registration = JsonElement.Parse(await _pair.ReceiveAsync());
		await _pair.SendAsync(Authorized);
		await connect;

		Assert.Multiple(() =>
		{
			Assert.That(registration.GetProperty("action").GetString(), Is.EqualTo("registerClient"));
			Assert.That(registration.GetProperty("payload").GetProperty("clientKey").GetString(),
				Is.EqualTo("my-key"));
			Assert.That(client.IsConnected, Is.True);
		});
	}

	[Test]
	public async Task A_rejected_key_fails_with_an_authentication_error()
	{
		using var client = CreateClient([59129]);

		var connect = client.ConnectAsync("wrong", CancellationToken.None);
		await _pair.ReceiveAsync();
		await _pair.SendAsync(
			"""{"action":"registerClient","payload":{"status":{"code":401,"description":"unauthorized"}}}""");

		await Assert.ThrowsAsync<VoicemodAuthenticationException>(() => connect);
		Assert.That(client.IsConnected, Is.False);
	}

	[Test]
	public async Task The_client_falls_back_to_the_next_port_when_one_is_closed()
	{
		var tried = new List<Uri>();
		using var client = new VoicemodClient((uri, _) =>
			{
				tried.Add(uri);
				return uri.Port == 20000
					? Task.FromResult(_pair.Client)
					: Task.FromException<WebSocket>(new WebSocketException("refused"));
			},
			[59129, 20000, 39273]);

		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		await _pair.ReceiveAsync();
		await _pair.SendAsync(Authorized);
		await connect;

		Assert.That(tried.Select(uri => uri.ToString()),
			Is.EqualTo(new[] { "ws://localhost:59129/v1/", "ws://localhost:20000/v1/" }));
	}

	[Test]
	public async Task No_listening_port_means_voicemod_is_unavailable()
	{
		using var client = new VoicemodClient((_, _)
				=> Task.FromException<WebSocket>(new WebSocketException("refused")),
			[59129, 20000]);

		await Assert.ThrowsAsync<VoicemodUnavailableException>(() => client.ConnectAsync("my-key", CancellationToken.None));
	}

	[Test]
	public async Task A_connection_closed_before_the_answer_is_not_mistaken_for_a_rejected_key()
	{
		using var client = CreateClient([59129]);

		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		await _pair.ReceiveAsync();
		_pair.Break();

		await Assert.ThrowsAsync<VoicemodUnavailableException>(() => connect);
	}

	[Test]
	public async Task Messages_without_a_request_id_still_reach_the_subscriber()
	{
		using var client = CreateClient([59129]);
		var received = new List<VoicemodMessage>();
		client.MessageReceived += (_, message) => received.Add(message);

		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		await _pair.ReceiveAsync();
		await _pair.SendAsync(Authorized);
		await connect;
		await _pair.SendAsync(
			"""{"actionType":"toggleHearMyVoice","actionID":null,"appVersion":"2.0","actionObject":{"value":true}}""");

		await FakeVoicemodClient.WaitForAsync(() => received.Count == 1, "the message");
		Assert.That(received[0].Type, Is.EqualTo("toggleHearMyVoice"));
		Assert.That(received[0].Body.GetProperty("value").GetBoolean(), Is.True);
	}

	[Test]
	public async Task An_oversized_message_is_skipped_and_the_session_keeps_running()
	{
		using var client = CreateClient([59129]);
		var received = new List<VoicemodMessage>();
		var disconnected = false;
		client.MessageReceived += (_, message) => received.Add(message);
		client.Disconnected += (_, _) => disconnected = true;

		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		await _pair.ReceiveAsync();
		await _pair.SendAsync(Authorized);
		await connect;
		var pictures = new string('A', VoicemodClient.MaxMessageBytes + 1);
		await _pair.SendAsync(
			$$$"""{"actionType":"getMemes","actionObject":{"listOfMemes":[{"Image":"{{{pictures}}}"}]}}""");
		await _pair.SendAsync("""{"actionType":"voiceChangerEnabledEvent","actionObject":{}}""");

		await FakeVoicemodClient.WaitForAsync(() => received.Count == 1, "the next message");
		Assert.Multiple(() =>
		{
			Assert.That(received.Single().Type, Is.EqualTo("voiceChangerEnabledEvent"));
			Assert.That(disconnected, Is.False);
		});
	}

	[Test]
	public async Task A_request_carries_an_action_an_id_and_the_payload()
	{
		using var client = CreateClient([59129]);
		var connect = client.ConnectAsync("my-key", CancellationToken.None);
		await _pair.ReceiveAsync();
		await _pair.SendAsync(Authorized);
		await connect;

		await client.SendAsync("playMeme",
			new Dictionary<string, object?> { ["FileName"] = "sound-1", ["IsKeyDown"] = true });
		var request = JsonElement.Parse(await _pair.ReceiveAsync());

		Assert.Multiple(() =>
		{
			Assert.That(request.GetProperty("action").GetString(), Is.EqualTo("playMeme"));
			Assert.That(request.GetProperty("id").GetString(), Is.Not.Empty);
			Assert.That(request.GetProperty("payload").GetProperty("FileName").GetString(), Is.EqualTo("sound-1"));
			Assert.That(request.GetProperty("payload").GetProperty("IsKeyDown").GetBoolean(), Is.True);
		});
	}

	private VoicemodClient CreateClient(IReadOnlyList<int> ports)
	{
		return new VoicemodClient((_, _) => Task.FromResult(_pair.Client),
			ports,
			registrationTimeout: TimeSpan.FromSeconds(3));
	}
}
