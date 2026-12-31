using System.Diagnostics;
using System.Net;
using System.Text;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Calendar;
using MacroDeckHost.Integrations.HomeAssistant;
using MacroDeckHost.Integrations.HomeAssistant.Actions;
using MacroDeckHost.Integrations.HomeAssistant.Configuration;
using MacroDeckHost.Integrations.HomeAssistant.Connections;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;

namespace MacroDeckHost.Tests.UnitTests.HomeAssistant;

[TestFixture]
internal sealed class HomeAssistantCalendarTests
{
	private const string CalendarsJson = """
										 [
										 	{ "entity_id": "calendar.family", "name": "Family" },
										 	{ "entity_id": "calendar.holidays", "name": "Holidays" }
										 ]
										 """;

	private const string FamilyEventsJson = """
											[
												{
													"summary": "Dentist",
													"start": { "dateTime": "2026-12-14T09:00:00+01:00" },
													"end": { "dateTime": "2026-12-14T10:00:00+01:00" },
													"location": "https://meet.example.com/dentist",
													"description": "Bring the card",
													"uid": "abc"
												},
												{
													"summary": "Standup",
													"start": { "dateTime": "2026-12-15T08:00:00+01:00" },
													"end": { "dateTime": "2026-12-15T08:15:00+01:00" },
													"uid": "series",
													"recurrence_id": "20261215T070000Z"
												},
												{
													"summary": "Standup",
													"start": { "dateTime": "2026-12-16T08:00:00+01:00" },
													"end": { "dateTime": "2026-12-16T08:15:00+01:00" },
													"uid": "series",
													"recurrence_id": "20261216T070000Z"
												},
												{
													"summary": "Trip",
													"start": { "date": "2026-12-20" },
													"end": { "date": "2026-12-22" },
													"location": "Vienna"
												}
											]
											""";

	private static readonly DateTimeOffset _from = new(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
	private static readonly DateTimeOffset _to = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);

	private StubHandler _http = null!;
	private HomeAssistantIntegration? _integration;
	private HomeAssistantConnection? _connection;
	private FakeHomeAssistantClient? _client;

	[SetUp]
	public void SetUp()
	{
		_http = new StubHandler();
	}

	[TearDown]
	public void TearDown()
	{
		_integration?.Dispose();
		_connection?.Dispose();
		_client?.Dispose();
		_http.Dispose();
	}

	[Test]
	public async Task An_instance_with_calendars_is_an_account_before_the_websocket_is_connected()
	{
		_http.Respond("/ha/api/calendars", CalendarsJson);
		var accountId = await InitializeAsync("https://ha.example.com/ha");

		var accounts = _integration!.GetAccounts();
		var calendars = await _integration.GetCalendarsAsync(accountId, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(accounts.Select(account => account.Id), Is.EqualTo(new[] { accountId }));
			Assert.That(accounts[0].DisplayName, Is.EqualTo("Home Assistant"));
			Assert.That(calendars.Select(calendar => calendar.Id),
				Is.EqualTo(new[] { "calendar.family", "calendar.holidays" }));
			Assert.That(calendars.Select(calendar => calendar.Name), Is.EqualTo(new[] { "Family", "Holidays" }));
			Assert.That(_http.Authorizations, Has.All.EqualTo("Bearer the-token"));
		});
	}

	[Test]
	public async Task An_unconfigured_instance_has_no_calendar_account()
	{
		_integration = new HomeAssistantIntegration(FailingClient,
			new HomeAssistantCalendarApi(_http.Client()),
			TimeProvider.System);
		await _integration.InitializeAsync(new FakeHomeAssistantIntegrationContext());

		Assert.That(_integration.GetAccounts(), Is.Empty);
	}

	[Test]
	public async Task An_instance_without_calendars_is_no_calendar_account()
	{
		_http.Respond("/api/calendars", "[]");

		var (_, context) = await InitializeWithContextAsync("http://homeassistant.local:8123");

		Assert.Multiple(() =>
		{
			Assert.That(_integration!.GetAccounts(), Is.Empty);
			Assert.That(context.ConfigStore.Stored(HomeAssistantConfigKeys.HasCalendars), Is.EqualTo("false"));
		});
	}

	[Test]
	public async Task An_instance_that_had_calendars_stays_an_account_when_it_is_offline_at_start()
	{
		_http.Respond("/api/calendars", "{}", HttpStatusCode.ServiceUnavailable);

		var (accountId, _) = await InitializeWithContextAsync("http://homeassistant.local:8123", "true");

		Assert.That(_integration!.GetAccounts().Select(account => account.Id), Is.EqualTo(new[] { accountId }));
	}

	[Test]
	public async Task An_instance_that_never_answered_is_no_calendar_account()
	{
		_http.Respond("/api/calendars", "{}", HttpStatusCode.ServiceUnavailable);

		await InitializeWithContextAsync("http://homeassistant.local:8123");

		Assert.That(_integration!.GetAccounts(), Is.Empty);
	}

	[Test]
	public async Task A_calendar_the_live_connection_sees_later_makes_the_instance_an_account_and_is_remembered()
	{
		_http.Respond("/api/calendars", "[]");
		_client = ConnectingClient();
		_integration = new HomeAssistantIntegration(() => _client,
			new HomeAssistantCalendarApi(_http.Client()),
			TimeProvider.System);
		var context = new FakeHomeAssistantIntegrationContext();
		context.ConfigStore.AddEntry("Home Assistant",
			new Dictionary<string, string?>(StringComparer.Ordinal)
			{
				[HomeAssistantConfigKeys.BaseUrl] = "http://homeassistant.local:8123",
				[HomeAssistantConfigKeys.Token] = "the-token"
			});

		await _integration.InitializeAsync(context);

		await WaitForAsync(() => _integration.GetAccounts().Count == 1);
		_http.Respond("/api/calendars", CalendarsJson);
		await _integration.GetCalendarsAsync(_integration.GetAccounts()[0].Id, CancellationToken.None);

		Assert.That(context.ConfigStore.Stored(HomeAssistantConfigKeys.HasCalendars), Is.EqualTo("true"));
	}

	[Test]
	public async Task Events_of_every_calendar_are_read_with_their_times_and_details()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", FamilyEventsJson);
		_http.Respond("/api/calendars/calendar.holidays", "[]");
		var accountId = await InitializeAsync("http://homeassistant.local:8123");

		var events = await ReadEventsAsync(accountId);

		var dentist = events.Single(e => e.Title == "Dentist");
		var trip = events.Single(e => e.Title == "Trip");
		var standups = events.Where(e => e.Title == "Standup").ToList();
		Assert.Multiple(() =>
		{
			Assert.That(events, Has.Count.EqualTo(4));
			Assert.That(dentist.CalendarId, Is.EqualTo("calendar.family"));
			Assert.That(dentist.Start, Is.EqualTo(new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero)));
			Assert.That(dentist.End, Is.EqualTo(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero)));
			Assert.That(dentist.IsAllDay, Is.False);
			Assert.That(dentist.Description, Is.EqualTo("Bring the card"));
			Assert.That(dentist.MeetingUrl, Is.EqualTo("https://meet.example.com/dentist"));
			Assert.That(trip.IsAllDay, Is.True);
			Assert.That(trip.Start.Date, Is.EqualTo(new DateTime(2026, 12, 20)));
			Assert.That(trip.End.Date, Is.EqualTo(new DateTime(2026, 12, 22)));
			Assert.That(trip.MeetingUrl, Is.Null);
			Assert.That(standups.Select(e => e.Id).Distinct().Count(), Is.EqualTo(2));
			Assert.That(_http.Requests.Single(r => r.Contains("calendar.family", StringComparison.Ordinal)),
				Does.Contain("start=2026-12-13T00%3A00%3A00Z").And.Contain("end=2026-12-31T00%3A00%3A00Z"));
		});
	}

	[Test]
	public async Task Event_ids_stay_the_same_across_reads_and_find_the_event_again()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", FamilyEventsJson);
		_http.Respond("/api/calendars/calendar.holidays", "[]");
		var accountId = await InitializeAsync("http://homeassistant.local:8123");

		var first = await ReadEventsAsync(accountId);
		var second = await ReadEventsAsync(accountId);
		var dentist = first.Single(e => e.Title == "Dentist");
		var trip = first.Single(e => e.Title == "Trip");

		var foundDentist = await _integration!.GetEventAsync(accountId,
			"calendar.family",
			dentist.Id,
			CancellationToken.None);
		var foundTrip = await _integration.GetEventAsync(accountId,
			"calendar.family",
			trip.Id,
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(second.Select(e => e.Id), Is.EquivalentTo(first.Select(e => e.Id)));
			Assert.That(foundDentist?.Title, Is.EqualTo("Dentist"));
			Assert.That(foundTrip?.Title, Is.EqualTo("Trip"));
		});
	}

	[Test]
	public async Task An_event_that_is_gone_is_not_found()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", FamilyEventsJson);
		var accountId = await InitializeAsync("http://homeassistant.local:8123");
		var dentist = (await _integration!.GetEventsAsync(accountId,
			new CalendarEventQuery { From = _from, To = _to, CalendarIds = ["calendar.family"] },
			CancellationToken.None)).Single(e => e.Title == "Dentist");

		_http.Respond("/api/calendars/calendar.family", "[]");
		var found = await _integration.GetEventAsync(accountId,
			"calendar.family",
			dentist.Id,
			CancellationToken.None);

		Assert.That(found, Is.Null);
	}

	[Test]
	public async Task An_event_of_a_calendar_that_was_removed_is_not_found()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", FamilyEventsJson);
		var accountId = await InitializeAsync("http://homeassistant.local:8123");
		var dentist = (await _integration!.GetEventsAsync(accountId,
			new CalendarEventQuery { From = _from, To = _to, CalendarIds = ["calendar.family"] },
			CancellationToken.None)).Single(e => e.Title == "Dentist");

		_http.Respond("/api/calendars/calendar.family", "{}", HttpStatusCode.BadRequest);
		var found = await _integration.GetEventAsync(accountId,
			"calendar.family",
			dentist.Id,
			CancellationToken.None);

		Assert.That(found, Is.Null);
	}

	[Test]
	public async Task A_calendar_that_was_removed_is_skipped_while_the_others_are_read()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", FamilyEventsJson);
		_http.Respond("/api/calendars/calendar.holidays", "{}", HttpStatusCode.BadRequest);
		var accountId = await InitializeAsync("http://homeassistant.local:8123");

		var events = await ReadEventsAsync(accountId);

		Assert.That(events, Has.Count.EqualTo(4));
	}

	[Test]
	public async Task A_server_failure_fails_the_whole_read_without_asking_the_next_calendar()
	{
		_http.Respond("/api/calendars", CalendarsJson);
		_http.Respond("/api/calendars/calendar.family", "{}", HttpStatusCode.InternalServerError);
		_http.Respond("/api/calendars/calendar.holidays", "[]");
		var accountId = await InitializeAsync("http://homeassistant.local:8123");

		await Assert.ThrowsAsync<HttpRequestException>(() => ReadEventsAsync(accountId));
		Assert.That(_http.Requests, Has.None.Contains("calendar.holidays"));
	}

	[Test]
	public void The_http_base_keeps_a_reverse_proxy_path()
	{
		var webSocket = HomeAssistantEndpoint.TryBuild("https://example.com/ha")!;

		Assert.That(HomeAssistantEndpoint.HttpBase(webSocket), Is.EqualTo(new Uri("https://example.com/ha/")));
	}

	[Test]
	public async Task Creating_a_timed_event_starts_it_after_the_offset_in_local_time()
	{
		var time = LocalTime(TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));
		await ConnectAsync();

		var result = await Execute(time,
			(CalendarEventActionDefinition.CalendarParameterName, "calendar.family"),
			(CalendarEventActionDefinition.TitleParameterName, "Focus"),
			(CalendarEventActionDefinition.StartsInParameterName, 900_000d),
			(CalendarEventActionDefinition.DurationParameterName, 1_800_000d),
			(CalendarEventActionDefinition.LocationParameterName, "Office"));

		var payload = _client!.PayloadOf("call_service")!;
		var data = (IReadOnlyDictionary<string, object?>)payload["service_data"]!;
		var target = (IReadOnlyDictionary<string, object?>)payload["target"]!;
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(payload["domain"], Is.EqualTo("calendar"));
			Assert.That(payload["service"], Is.EqualTo("create_event"));
			Assert.That(target["entity_id"], Is.EqualTo("calendar.family"));
			Assert.That(data["summary"], Is.EqualTo("Focus"));
			Assert.That(data["start_date_time"], Is.EqualTo("2026-12-13T23:45:00+01:00"));
			Assert.That(data["end_date_time"], Is.EqualTo("2026-12-14T00:15:00+01:00"));
			Assert.That(data["location"], Is.EqualTo("Office"));
			Assert.That(data.ContainsKey("start_date"), Is.False);
		});
	}

	[Test]
	public async Task Creating_an_all_day_event_uses_the_local_date()
	{
		var time = LocalTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"));
		await ConnectAsync();

		var result = await Execute(time,
			(CalendarEventActionDefinition.CalendarParameterName, "calendar.family"),
			(CalendarEventActionDefinition.TitleParameterName, "Holiday"),
			(CalendarEventActionDefinition.AllDayParameterName, true),
			(CalendarEventActionDefinition.DurationParameterName, 90_000_000d));

		var payload = _client!.PayloadOf("call_service")!;
		var data = (IReadOnlyDictionary<string, object?>)payload["service_data"]!;
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(data["start_date"], Is.EqualTo("2026-12-14"));
			Assert.That(data["end_date"], Is.EqualTo("2026-12-16"));
			Assert.That(data.ContainsKey("start_date_time"), Is.False);
		});
	}

	[Test]
	public async Task An_all_day_event_that_starts_after_a_clock_change_lands_on_the_local_day()
	{
		var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
		var time = new LocalClock(new DateTimeOffset(2027, 3, 27, 22, 20, 0, TimeSpan.Zero), berlin);
		await ConnectAsync();

		await Execute(time,
			(CalendarEventActionDefinition.CalendarParameterName, "calendar.family"),
			(CalendarEventActionDefinition.TitleParameterName, "Spring"),
			(CalendarEventActionDefinition.AllDayParameterName, true),
			(CalendarEventActionDefinition.StartsInParameterName, 86_400_000d));

		var payload = _client!.PayloadOf("call_service")!;
		var data = (IReadOnlyDictionary<string, object?>)payload["service_data"]!;
		Assert.That(data["start_date"], Is.EqualTo("2027-03-29"));
	}

	[Test]
	public async Task Creating_an_event_with_no_length_is_rejected()
	{
		await ConnectAsync();

		var result = await Execute(TimeProvider.System,
			(CalendarEventActionDefinition.CalendarParameterName, "calendar.family"),
			(CalendarEventActionDefinition.TitleParameterName, "Focus"),
			(CalendarEventActionDefinition.DurationParameterName, 0d));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(_client!.RequestNames, Has.None.EqualTo("call_service"));
		});
	}

	[Test]
	public async Task Creating_an_event_without_a_connection_is_rejected()
	{
		var definition = new CalendarEventActionDefinition(() => null, TimeProvider.System);

		var result = await definition.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = new Dictionary<string, object>
				{
					[CalendarEventActionDefinition.CalendarParameterName] = "calendar.family",
					[CalendarEventActionDefinition.TitleParameterName] = "Focus"
				}
			});

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.NotConnected));
	}

	[Test]
	public async Task The_calendar_picker_offers_only_calendars_that_accept_new_events()
	{
		await ConnectAsync();
		var definition = new CalendarEventActionDefinition(() => _connection, TimeProvider.System);

		var options = await definition.GetDynamicOptionsAsync(new DynamicOptionsContext
			{
				ParameterName = CalendarEventActionDefinition.CalendarParameterName,
				CurrentParameters = new Dictionary<string, object?>()
			},
			CancellationToken.None);

		Assert.That(options.Options.Select(option => option.Value), Is.EqualTo(new[] { "calendar.family" }));
	}

	private static FakeHomeAssistantClient FailingClient()
	{
		return new FakeHomeAssistantClient { ConnectException = new HttpRequestException("offline") };
	}

	private static LocalClock LocalTime(TimeZoneInfo zone)
	{
		return new LocalClock(new DateTimeOffset(2026, 12, 13, 22, 30, 0, TimeSpan.Zero), zone);
	}

	private async Task<string> InitializeAsync(string baseUrl)
	{
		return (await InitializeWithContextAsync(baseUrl)).AccountId;
	}

	private async Task<(string AccountId, FakeHomeAssistantIntegrationContext Context)> InitializeWithContextAsync(
		string baseUrl,
		string? hasCalendars = null)
	{
		_integration = new HomeAssistantIntegration(FailingClient,
			new HomeAssistantCalendarApi(_http.Client()),
			TimeProvider.System);
		var context = new FakeHomeAssistantIntegrationContext();
		var entryId = context.ConfigStore.AddEntry("Home Assistant",
			new Dictionary<string, string?>(StringComparer.Ordinal)
			{
				[HomeAssistantConfigKeys.BaseUrl] = baseUrl,
				[HomeAssistantConfigKeys.Token] = "the-token",
				[HomeAssistantConfigKeys.HasCalendars] = hasCalendars
			});

		await _integration.InitializeAsync(context);
		return (entryId.ToString("D"), context);
	}

	private async Task<IReadOnlyList<CalendarEvent>> ReadEventsAsync(string accountId)
	{
		return await _integration!.GetEventsAsync(accountId,
			new CalendarEventQuery { From = _from, To = _to },
			CancellationToken.None);
	}

	private static FakeHomeAssistantClient ConnectingClient()
	{
		return new FakeHomeAssistantClient
		{
			Responses =
			{
				["get_states"] = """
								 [
								 	{ "entity_id": "calendar.family", "state": "off", "attributes": { "supported_features": 7 } },
								 	{ "entity_id": "calendar.holidays", "state": "off", "attributes": { "supported_features": 0 } },
								 	{ "entity_id": "light.kitchen", "state": "on", "attributes": { "supported_features": 1 } }
								 ]
								 """,
				["get_config"] = """{ "location_name": "Home", "version": "2026.8.0" }""",
				["get_services"] = "{}",
				["config/area_registry/list"] = "[]",
				["config/device_registry/list"] = "[]",
				["config/entity_registry/list"] = "[]"
			}
		};
	}

	private static async Task WaitForAsync(Func<bool> condition)
	{
		var stopwatch = Stopwatch.StartNew();
		while (!condition() && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
		{
			await Task.Delay(10);
		}
	}

	private async Task ConnectAsync()
	{
		_client = ConnectingClient();

		_connection = new HomeAssistantConnection(() => _client!,
			new Uri("ws://homeassistant.local:8123/api/websocket"),
			"the-token");
		_connection.Start();

		await WaitForAsync(() => _connection.Entity("calendar.family") is not null);
		Assert.That(_connection.Entity("calendar.family"), Is.Not.Null, "Timed out waiting for the connection.");
	}

	private Task<ActionResult> Execute(TimeProvider time, params (string Name, object Value)[] parameters)
	{
		var definition = new CalendarEventActionDefinition(() => _connection, time);
		return definition.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal)
			});
	}

	private sealed class LocalClock(DateTimeOffset utcNow, TimeZoneInfo zone) : TimeProvider
	{
		public override TimeZoneInfo LocalTimeZone => zone;

		public override DateTimeOffset GetUtcNow()
		{
			return utcNow;
		}
	}

	private sealed class StubHandler : HttpMessageHandler
	{
		private readonly Dictionary<string, (string Body, HttpStatusCode Status)> _responses =
			new(StringComparer.Ordinal);

		public List<string> Requests { get; } = [];

		public List<string?> Authorizations { get; } = [];

		public void Respond(string path, string body, HttpStatusCode status = HttpStatusCode.OK)
		{
			_responses[path] = (body, status);
		}

		public HttpClient Client()
		{
			return new HttpClient(this, false);
		}

		protected override Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			Requests.Add(request.RequestUri!.PathAndQuery);
			Authorizations.Add(request.Headers.Authorization?.ToString());
			var path = Uri.UnescapeDataString(request.RequestUri.AbsolutePath);
			var (body, status) = _responses.GetValueOrDefault(path, ("[]", HttpStatusCode.BadRequest));
			return Task.FromResult(new HttpResponseMessage(status)
			{
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			});
		}
	}
}
