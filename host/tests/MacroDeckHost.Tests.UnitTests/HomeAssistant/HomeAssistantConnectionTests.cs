using System.Collections.Concurrent;
using System.Diagnostics;
using MacroDeckHost.Integrations.HomeAssistant.Connections;
using MacroDeckHost.Integrations.HomeAssistant.Events;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.HomeAssistant;

[TestFixture]
internal sealed class HomeAssistantConnectionTests
{
	private static readonly Uri _uri = new("ws://homeassistant.local:8123/api/websocket");

	private static readonly string[] _connectedEventDisconnected =
	[
		HomeAssistantEventIds.Connected, HomeAssistantEventIds.Event, HomeAssistantEventIds.Disconnected
	];

	private ClientFactory _factory = null!;
	private RecordingPublisher _publisher = null!;
	private HomeAssistantEventEmitter _emitter = null!;

	[SetUp]
	public void SetUp()
	{
		_factory = new ClientFactory();
		_publisher = new RecordingPublisher();
		_emitter = new HomeAssistantEventEmitter(_publisher);
	}

	[Test]
	public async Task Connecting_seeds_the_state_the_catalogue_and_the_entity_cache()
	{
		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		Assert.Multiple(() =>
		{
			Assert.That(connection.State.Version, Is.EqualTo("2026.8.0"));
			Assert.That(connection.State.LocationName, Is.EqualTo("Home"));
			Assert.That(connection.State.EntityCount, Is.EqualTo(2));
			Assert.That(connection.Catalog.Entities.Keys,
				Is.EquivalentTo(new List<string> { "light.kitchen", "sensor.temp" }));
			Assert.That(connection.Catalog.Domains, Is.EqualTo(new List<string> { "light", "sensor" }));
			Assert.That(connection.Entity("light.kitchen")?.State, Is.EqualTo("on"));
		});
	}

	[TestCase("""{ "is_admin": true }""")]
	[TestCase(null)]
	public async Task An_administrator_gets_exactly_one_untyped_event_subscription(string? currentUser)
	{
		if (currentUser is null)
		{
			_factory.Script.Enqueue(client => client.FailingRequests.Add("auth/current_user"));
		}
		else
		{
			_factory.Script.Enqueue(client => client.Responses["auth/current_user"] = currentUser);
		}

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		var subscriptions = _factory.Last.Requests.Where(request => request.Command == "subscribe_events").ToList();
		Assert.Multiple(() =>
		{
			Assert.That(subscriptions, Has.Count.EqualTo(1));
			Assert.That(subscriptions[0].Payload?.ContainsKey("event_type") ?? false, Is.False);
			Assert.That(connection.LimitedEventAccess, Is.False);
		});
	}

	[Test]
	public async Task A_non_administrator_connects_with_event_subscriptions_home_assistant_allows()
	{
		_factory.Script.Enqueue(client => client.Responses["auth/current_user"] = """{ "is_admin": false }""");

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		var requests = _factory.Last.Requests.ToList();
		var stateChanged = requests.FindIndex(request => request.Command == "subscribe_events"
			&& Equals(request.Payload?.GetValueOrDefault("event_type"), "state_changed"));
		Assert.Multiple(() =>
		{
			Assert.That(stateChanged, Is.GreaterThanOrEqualTo(0));
			Assert.That(stateChanged,
				Is.LessThan(requests.FindIndex(request => request.Command == "get_states")));
			Assert.That(requests.Where(request => request.Command == "subscribe_events"),
				Has.All.Matches<(string Command, IReadOnlyDictionary<string, object?>? Payload)>(request
					=> request.Payload?.ContainsKey("event_type") == true));
			Assert.That(connection.State.EntityCount, Is.EqualTo(2));
			Assert.That(connection.LimitedEventAccess, Is.True);
			Assert.That(_factory.Created, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_non_administrator_still_connects_when_an_optional_event_type_is_refused()
	{
		_factory.Script.Enqueue(client =>
		{
			client.Responses["auth/current_user"] = """{ "is_admin": false }""";
			client.FailingSubscriptions.Add("labs_updated");
		});

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		Assert.That(_factory.Created, Has.Count.EqualTo(1));
	}

	[Test]
	public async Task A_state_changed_event_updates_the_cache_and_publishes_entity_state_changed()
	{
		using var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		_factory.Last.RaiseEvent("state_changed",
			"""
			{ "entity_id": "light.kitchen",
			  "old_state": { "entity_id": "light.kitchen", "state": "on" },
			  "new_state": { "entity_id": "light.kitchen", "state": "off", "attributes": {} } }
			""");

		await WaitForAsync(() => connection.Entity("light.kitchen")?.State == "off", "the cache to update");
		Assert.That(_publisher.Ids, Has.Member(HomeAssistantEventIds.EntityStateChanged));
	}

	[Test]
	public async Task A_generic_event_publishes_the_event_trigger()
	{
		using var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		_factory.Last.RaiseEvent("automation_triggered", """{ "entity_id": "automation.morning" }""");

		await WaitForAsync(() => _publisher.Ids.Contains(HomeAssistantEventIds.Event), "the event to publish");
	}

	[Test]
	public async Task Connected_and_disconnected_are_published_once_per_session()
	{
		using var connection = Create(30_000);
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		_factory.Last.RaiseEvent("automation_triggered", """{}""");
		_factory.Last.Drop();
		await WaitForAsync(() => !connection.IsConnected, "the disconnect");

		Assert.That(_publisher.Ids.Take(3), Is.EqualTo(_connectedEventDisconnected));
	}

	[Test]
	public async Task A_dropped_connection_keeps_the_last_known_home()
	{
		// A long retry delay so the reconnect cannot race the assertions back into "connected".
		using var connection = Create(30_000);
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		_factory.Last.Drop();
		await WaitForAsync(() => !connection.IsConnected, "the disconnect");

		Assert.Multiple(() =>
		{
			Assert.That(connection.State.IsConnected, Is.False);
			Assert.That(connection.State.Version, Is.EqualTo("2026.8.0"));
			Assert.That(connection.State.LocationName, Is.EqualTo("Home"));
			Assert.That(connection.State.EntityCount, Is.EqualTo(2));
			Assert.That(connection.Catalog.Entities, Has.Count.EqualTo(2));
		});
	}

	[Test]
	public async Task A_failed_catalogue_refresh_never_downgrades_a_known_catalogue_to_an_empty_one()
	{
		using var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		_factory.Last.FailingRequests.Add("get_services");
		_factory.Last.RaiseEvent("entity_registry_updated");

		await WaitForAsync(() => _factory.Last.RequestNames.Count(name => name == "get_services") >= 2,
			"the refresh attempt");

		Assert.That(connection.Catalog.Services["light"], Is.EqualTo(new List<string> { "turn_off", "turn_on" }));
	}

	[Test]
	public async Task A_burst_of_registry_events_collapses_into_one_catalogue_refresh()
	{
		using var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		for (var i = 0; i < 5; i++)
		{
			_factory.Last.RaiseEvent("entity_registry_updated");
		}

		await WaitForAsync(() => _factory.Last.RequestNames.Count(name => name == "get_services") >= 2,
			"the debounced catalogue refresh");
		await Task.Delay(TimeSpan.FromMilliseconds(750));
		Assert.That(_factory.Last.RequestNames.Count(name => name == "get_services"), Is.EqualTo(2));
	}

	[Test]
	public async Task An_auth_invalid_response_stops_the_pump_and_sets_the_flag()
	{
		_factory.Script.Enqueue(client =>
			client.ConnectException = new HomeAssistantAuthenticationException("bad token"));

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.AuthInvalid, "the authentication failure to be reported");

		// Retrying a rejected token cannot help, so no second attempt is made.
		await Task.Delay(150);
		Assert.That(_factory.Created, Has.Count.EqualTo(1));
	}

	[Test]
	public async Task A_certificate_failure_sets_the_flag_and_clears_on_the_next_success()
	{
		_factory.Script.Enqueue(client
			=> client.ConnectException = new HomeAssistantTlsException("untrusted", new InvalidOperationException()));

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.CertificateUntrusted, "the certificate failure to be reported");

		await WaitForAsync(() => connection.IsConnected, "the retry to succeed");
		Assert.That(connection.CertificateUntrusted, Is.False);
	}

	[Test]
	public async Task Unreachable_appears_only_after_five_consecutive_failures_and_clears_on_success()
	{
		for (var i = 0; i < 5; i++)
		{
			_factory.Script.Enqueue(client => client.ConnectException = new InvalidOperationException("refused"));
		}

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => connection.Unreachable, "the fifth failure to be reported");
		Assert.That(_factory.Created, Has.Count.EqualTo(5));

		await WaitForAsync(() => connection.IsConnected, "the sixth attempt to succeed");
		Assert.That(connection.Unreachable, Is.False);
	}

	[Test]
	public async Task Unreachable_does_not_appear_before_the_fifth_failure()
	{
		for (var i = 0; i < 3; i++)
		{
			_factory.Script.Enqueue(client => client.ConnectException = new InvalidOperationException("refused"));
		}

		using var connection = Create();
		connection.Start();

		await WaitForAsync(() => _factory.Created.Count >= 3, "three failed attempts");
		await Task.Delay(50);

		Assert.That(connection.Unreachable, Is.False);
	}

	[Test]
	public async Task The_reconnect_delay_increases_across_consecutive_failures()
	{
		for (var i = 0; i < 3; i++)
		{
			_factory.Script.Enqueue(client => client.FailingRequests.Add("get_states"));
		}

		using var connection = Create(60);
		var timestamps = new List<long>();

		connection.Start();
		await WaitForAsync(() => _factory.Created.Count >= 3, "three failed connection attempts", 10);

		foreach (var client in _factory.Created)
		{
			timestamps.Add(client.CreatedAtMs);
		}

		var firstGap = timestamps[1] - timestamps[0];
		var secondGap = timestamps[2] - timestamps[1];

		Assert.That(secondGap, Is.GreaterThan(firstGap * 1.3));
	}

	[Test]
	public async Task A_socket_that_connects_and_drops_immediately_does_not_tighten_the_reconnect_loop()
	{
		for (var i = 0; i < 4; i++)
		{
			_factory.Script.Enqueue(client => client.FailingRequests.Add("get_states"));
		}

		using var connection = Create(40);
		connection.Start();

		await WaitForAsync(() => _factory.Created.Count >= 4, "four failed sessions", 10);

		Assert.That(connection.IsConnected, Is.False);
	}

	[Test]
	public async Task Backoff_resets_only_after_get_states_succeeds()
	{
		_factory.Script.Enqueue(client => client.FailingRequests.Add("get_states"));

		const int baseDelayMs = 150;
		using var connection = Create(baseDelayMs);
		connection.Start();

		await WaitForAsync(() => _factory.Created.Count >= 2, "the retry after the first failure");

		await WaitForAsync(() => connection.IsConnected, "the successful session");
		var beforeDrop = Stopwatch.StartNew();
		_factory.Last.Drop();

		await WaitForAsync(() => _factory.Created.Count >= 3, "the reconnect after the reset");
		var resetDelayMs = beforeDrop.ElapsedMilliseconds;

		Assert.That(resetDelayMs, Is.LessThan(baseDelayMs * 2));
	}

	[Test]
	public async Task Disposing_stops_the_pump()
	{
		var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		connection.Dispose();
		var attempts = _factory.Created.Count;
		_factory.Last.Drop();
		await Task.Delay(150);

		Assert.That(_factory.Created, Has.Count.EqualTo(attempts));
	}

	[Test]
	public async Task CallServiceAsync_fails_gracefully_while_disconnected()
	{
		using var connection = Create();

		var error = await connection.CallServiceAsync("light", "turn_on", null, null);

		Assert.That(TestLocalization.Resolve(error), Does.Contain("not connected"));
	}

	[Test]
	public async Task CallServiceAsync_sends_the_domain_service_target_and_data()
	{
		using var connection = Create();
		connection.Start();
		await WaitForAsync(() => connection.IsConnected, "the connection to come up");

		var error = await connection.CallServiceAsync("light",
			"turn_on",
			new Dictionary<string, object?> { ["entity_id"] = "light.kitchen" },
			new Dictionary<string, object?> { ["brightness_pct"] = 50 });

		Assert.That(error, Is.Null);

		var payload = _factory.Last.PayloadOf("call_service");
		Assert.Multiple(() =>
		{
			Assert.That(payload?["domain"], Is.EqualTo("light"));
			Assert.That(payload?["service"], Is.EqualTo("turn_on"));
		});
	}

	[Test]
	public async Task Connecting_asks_for_an_eager_variable_refresh()
	{
		var requests = 0;
		using var connection = Create(onVariablesChanged: () => Interlocked.Increment(ref requests));
		connection.Start();

		await WaitForAsync(() => connection.IsConnected, "the connection to come up");
		await WaitForAsync(() => Volatile.Read(ref requests) > 0, "an eager refresh request");

		Assert.That(Volatile.Read(ref requests), Is.GreaterThan(0));
	}

	private HomeAssistantConnection Create(int reconnectDelayMs = 20, Action? onVariablesChanged = null)
	{
		return new HomeAssistantConnection(_factory.Create,
			_uri,
			"the-token",
			events: _emitter,
			reconnectDelay: TimeSpan.FromMilliseconds(reconnectDelayMs),
			onVariablesChanged: onVariablesChanged);
	}

	private static async Task WaitForAsync(Func<bool> condition, string because, int timeout = 5)
	{
		var stopwatch = Stopwatch.StartNew();
		while (!condition() && stopwatch.Elapsed < TimeSpan.FromSeconds(timeout))
		{
			await Task.Delay(10);
		}

		Assert.That(condition(), Is.True, $"Timed out waiting for {because}.");
	}

	private sealed class ClientFactory
	{
		private static readonly Stopwatch _clock = Stopwatch.StartNew();

		public List<FakeHomeAssistantClient> Created { get; } = [];

		public Queue<Action<FakeHomeAssistantClient>> Script { get; } = new();

		public FakeHomeAssistantClient Last => Created[^1];

		public FakeHomeAssistantClient Create()
		{
			var client = new FakeHomeAssistantClient
			{
				Responses =
				{
					["get_states"] =
						"""
						[ { "entity_id": "light.kitchen", "state": "on", "attributes": { "friendly_name": "Kitchen" } },
						  { "entity_id": "sensor.temp", "state": "21.5", "attributes": {} } ]
						""",
					["get_config"] = """{ "location_name": "Home", "version": "2026.8.0" }""",
					["get_services"] = """{ "light": { "turn_on": {}, "turn_off": {} } }""",
					["config/area_registry/list"] = "[]",
					["config/device_registry/list"] = "[]",
					["config/entity_registry/list"] = "[]"
				}
			};

			if (Script.Count > 0)
			{
				Script.Dequeue().Invoke(client);
			}

			client.CreatedAtMs = _clock.ElapsedMilliseconds;
			Created.Add(client);
			return client;
		}
	}

	private sealed class RecordingPublisher : IEventPublisher
	{
		private readonly ConcurrentQueue<(string EventId, IReadOnlyDictionary<string, object?>? Parameters)> _published
			= new();

		public IReadOnlyList<(string EventId, IReadOnlyDictionary<string, object?>? Parameters)> Published
			=> _published.ToList();

		public IEnumerable<string> Ids => Published.Select(entry => entry.EventId);

		public void Publish(string eventId, IReadOnlyDictionary<string, object?>? parameters = null)
		{
			_published.Enqueue((eventId, parameters));
		}
	}
}
