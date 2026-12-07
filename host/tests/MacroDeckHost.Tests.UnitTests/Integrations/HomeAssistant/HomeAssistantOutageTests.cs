using System.Text.Json;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;
using MacroDeckHost.Integrations.HomeAssistant.State;
using MacroDeckHost.Integrations.HomeAssistant.Variables;
using MacroDeck.Sdk.Variables;

namespace MacroDeckHost.Tests.UnitTests.Integrations.HomeAssistant;

[TestFixture]
internal sealed class HomeAssistantOutageTests
{
	private const string ThermostatTemperature = "entity/climate.upstairs/temperature";
	private const string ThermostatState = "entity/climate.upstairs/state";
	private const string SensorState = "entity/sensor.living_room_temperature/state";
	private const string HelperState = "entity/input_number.target/state";

	private const string Thermostat =
		"""{ "entity_id": "climate.upstairs", "state": "heat", "attributes": { "temperature": 21.5, "current_temperature": 20.9, "min_temp": 7, "max_temp": 35 } }""";

	private const string Sensor =
		"""{ "entity_id": "sensor.living_room_temperature", "state": "21.5", "attributes": { "unit_of_measurement": "°C" } }""";

	private const string Helper =
		"""{ "entity_id": "input_number.target", "state": "42", "attributes": { "min": 0, "max": 100, "step": 1 } }""";

	[Test]
	public async Task An_unavailable_thermostat_keeps_its_temperature_and_reports_its_state()
	{
		var home = new Home(Thermostat);
		await home.SubscribeAsync(ThermostatTemperature, ThermostatState);

		home.Push(Lost("climate.upstairs"));

		var published = home.Sink.Values.Single();
		await Assert.MultipleAsync(async () =>
		{
			Assert.That(published.Id, Is.EqualTo(ThermostatState));
			Assert.That(published.Reading.Value, Is.EqualTo("unavailable"));
			Assert.That((await home.Catalog.ReadAsync(ThermostatState)).Value, Is.EqualTo("unavailable"));
		});
	}

	[Test]
	public async Task A_reachable_thermostat_in_an_unknown_mode_keeps_publishing_its_temperature()
	{
		var home = new Home(Thermostat);
		await home.SubscribeAsync(ThermostatTemperature);

		home.Push(
			"""{ "entity_id": "climate.upstairs", "state": "unknown", "attributes": { "temperature": 20, "min_temp": 7, "max_temp": 35 } }""");

		var published = home.Sink.Values.Single();
		Assert.Multiple(() =>
		{
			Assert.That(published.Id, Is.EqualTo(ThermostatTemperature));
			Assert.That(published.Reading.Value, Is.EqualTo(20d));
		});
	}

	[TestCase(Sensor, "sensor.living_room_temperature", SensorState)]
	[TestCase(Helper, "input_number.target", HelperState)]
	public async Task A_value_carried_by_the_state_itself_is_kept_through_an_outage(
		string entity,
		string entityId,
		string id)
	{
		var home = new Home(entity);
		await home.SubscribeAsync(id);

		home.Push(Lost(entityId));

		Assert.That(home.Sink.Values, Is.Empty);
	}

	[Test]
	public async Task The_temperature_is_published_again_when_the_thermostat_comes_back()
	{
		var home = new Home(Thermostat);
		await home.SubscribeAsync(ThermostatTemperature);
		home.Push(Lost("climate.upstairs"));

		home.Push(
			"""{ "entity_id": "climate.upstairs", "state": "heat", "attributes": { "temperature": 19, "min_temp": 7, "max_temp": 35 } }""");

		var published = home.Sink.Values.Single();
		Assert.Multiple(() =>
		{
			Assert.That(published.Id, Is.EqualTo(ThermostatTemperature));
			Assert.That(published.Reading.Value, Is.EqualTo(19d));
		});
	}

	[Test]
	public async Task An_attribute_missing_from_a_reachable_thermostat_is_still_unavailable()
	{
		var home = new Home(Thermostat);
		await home.SubscribeAsync(ThermostatTemperature);

		home.Push(
			"""{ "entity_id": "climate.upstairs", "state": "off", "attributes": { "temperature": null, "min_temp": 7, "max_temp": 35 } }""");

		var published = home.Sink.Values.Single();
		Assert.Multiple(() =>
		{
			Assert.That(published.Id, Is.EqualTo(ThermostatTemperature));
			Assert.That(published.Reading.Value, Is.Null);
		});
	}

	[Test]
	public async Task A_reconnect_or_resubscribe_during_an_outage_keeps_the_held_values()
	{
		var home = new Home(Thermostat, Sensor);
		await home.SubscribeAsync(ThermostatTemperature, ThermostatState, SensorState);
		home.Replace(Lost("climate.upstairs"), Lost("sensor.living_room_temperature"));

		await home.Catalog.PublishSubscribedAsync();
		var reply = await home.Catalog.SubscribeAsync([ThermostatTemperature, ThermostatState, SensorState]);

		Assert.Multiple(() =>
		{
			Assert.That(home.Sink.Values.Select(value => value.Id), Is.EqualTo(new[] { ThermostatState }));
			Assert.That(reply.Select(value => value.Id), Is.EqualTo(new[] { ThermostatState }));
		});
	}

	[Test]
	public async Task A_sensor_bound_during_an_outage_reads_unavailable_rather_than_a_number()
	{
		var home = new Home(Lost("sensor.living_room_temperature"));

		var reading = await home.Catalog.ReadAsync(SensorState);

		Assert.That(reading.Value, Is.Null);
	}

	private static string Lost(string entityId)
	{
		return
			$$"""{ "entity_id": "{{entityId}}", "state": "unavailable", "attributes": { "friendly_name": "Lost", "restored": true } }""";
	}

	private static HomeAssistantEntityState State(string json)
	{
		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		return new HomeAssistantEntityState(root.GetProperty("entity_id").GetString()!,
			root.GetProperty("state").GetString()!,
			root.GetProperty("attributes").Clone());
	}

	private sealed class Home
	{
		private readonly Dictionary<string, HomeAssistantEntityState> _entities = new(StringComparer.Ordinal);

		public Home(params string[] entities)
		{
			Replace(entities);
			var catalog = new HomeAssistantCatalog { Entities = _entities };
			Catalog = new HomeAssistantVariableCatalog(() => catalog);
		}

		public HomeAssistantVariableCatalog Catalog { get; }

		public RecordingSink Sink { get; } = new();

		public async Task SubscribeAsync(params string[] ids)
		{
			await Catalog.OnAttachedAsync(Sink);
			await Catalog.SubscribeAsync(ids);
		}

		public void Push(string json)
		{
			var state = State(json);
			_entities[state.EntityId] = state;
			Catalog.Push(state);
		}

		public void Replace(params string[] entities)
		{
			foreach (var state in entities.Select(State))
			{
				_entities[state.EntityId] = state;
			}
		}
	}

	private sealed class RecordingSink : IVariableSink
	{
		public List<VariableValue> Values { get; } = [];

		public Task PublishAsync(
			IReadOnlyCollection<VariableValue> values,
			CancellationToken cancellationToken = default)
		{
			Values.AddRange(values);
			return Task.CompletedTask;
		}

		public Task InvalidateCatalogAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}
	}
}
