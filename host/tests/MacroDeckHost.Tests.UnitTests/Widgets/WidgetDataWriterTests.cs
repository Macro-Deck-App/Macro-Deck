using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Infrastructure.Caching;
using MacroDeckHost.Infrastructure.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetDataWriterTests
{
	private const string Owner = "com.example.counter";

	private const string Schema = """{"type":"object","properties":{"count":{"type":"integer","minimum":0}}}""";

	private ProfileCache _cache = null!;
	private FolderCache _folders = null!;
	private RecordingMediator _mediator = null!;
	private ServiceProvider _services = null!;
	private WidgetDataWriter _writer = null!;
	private WidgetDataReader _reader = null!;
	private Guid _folderId;
	private string _typeId = null!;

	[SetUp]
	public async Task SetUp()
	{
		_cache = new ProfileCache(new InMemoryProfileStore(), new LoggerConfiguration().CreateLogger());
		await _cache.InitializeCache();
		_folders = new FolderCache(_cache);
		_mediator = new RecordingMediator();
		var secrets = new FakeSecretService();
		var widgetService = new WidgetService(_folders,
			_cache,
			_mediator,
			new WidgetSecretScrubber(secrets),
			new WidgetSecretCloner(secrets),
			new NullWidgetVariableCloner());
		_services = new ServiceCollection().AddSingleton<IWidgetService>(widgetService).BuildServiceProvider();

		var registry = new WidgetTypeRegistry(new RecordingMediator());
		_typeId = (await registry.Register(Owner, new WidgetTypeDescriptor("counter", "Counter", DataSchema: Schema)))
			.WidgetTypeId;

		_writer = new WidgetDataWriter(_folders,
			new WidgetDataSchemaProvider(registry),
			new WidgetDataWriteLock(),
			_services.GetRequiredService<IServiceScopeFactory>());
		_reader = new WidgetDataReader(_folders, _cache);

		var profileId = Guid.NewGuid();
		_folderId = Guid.NewGuid();
		await _cache.AddOrUpdate(new ProfileEntity { Id = profileId, Name = "P" });
		await _cache.AddOrUpdateFolder(new FolderEntity
		{
			Id = _folderId,
			ProfileId = profileId,
			Name = "F",
			Order = 0,
			Rows = 4,
			Columns = 4
		});
	}

	[TearDown]
	public async Task TearDown()
	{
		await _services.DisposeAsync();
		_cache.Dispose();
	}

	[Test]
	public async Task The_provider_writes_its_own_widget_and_reads_the_new_data_back()
	{
		var widget = Add(_typeId, """{"count":1,"label":"Hits"}""");

		var result = await _writer.WriteAsync(Owner, widget.Id.ToString(), Json("""{"count":2,"label":"Hits"}"""));

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_reader.Read(Owner, widget.Id.ToString())?.Data.GetProperty("count").GetInt32(), Is.EqualTo(2));
			Assert.That(Stored(widget.Id).Data, Is.EqualTo("""{"count":2,"label":"Hits"}"""));
		});
	}

	[Test]
	public async Task A_provider_write_is_published_as_the_type_providers_own_change()
	{
		var widget = Add(_typeId, """{"count":1}""");

		await _writer.WriteAsync(Owner, widget.Id.ToString(), Json("""{"count":2}"""));

		var published = _mediator.Published.OfType<WidgetUpdatedNotification>().Single();
		Assert.Multiple(() =>
		{
			Assert.That(published.DataChanged, Is.True);
			Assert.That(published.Source, Is.EqualTo(WidgetUpdateSource.TypeProvider));
		});
	}

	[Test]
	public async Task A_write_changes_only_the_data_and_keeps_where_the_widget_sits()
	{
		var widget = Add(_typeId, """{"count":1}""");
		_cache.UpdateWidgetPositions(_folderId, [new WidgetPlacement(widget.Id, 3, 2, 1, 1)]);

		await _writer.WriteAsync(Owner, widget.Id.ToString(), Json("""{"count":2}"""));

		var stored = Stored(widget.Id);
		Assert.Multiple(() =>
		{
			Assert.That((stored.PositionX, stored.PositionY), Is.EqualTo((3, 2)));
			Assert.That(stored.FolderId, Is.EqualTo(_folderId));
			Assert.That(stored.Type, Is.EqualTo(_typeId));
		});
	}

	[Test]
	public async Task Another_providers_and_a_built_in_widget_are_refused_as_not_owned()
	{
		var foreign = Add("com.example.other::counter", """{"count":1}""");
		var builtIn = Add(WidgetTypeIds.ActionButton, """{"label":"Mute"}""");

		var foreignResult = await _writer.WriteAsync(Owner, foreign.Id.ToString(), Json("""{"count":9}"""));
		var builtInResult = await _writer.WriteAsync(Owner, builtIn.Id.ToString(), Json("""{"label":"x"}"""));

		Assert.Multiple(() =>
		{
			Assert.That(foreignResult.Error, Is.EqualTo(WidgetDataWriteError.NotOwned));
			Assert.That(builtInResult.Error, Is.EqualTo(WidgetDataWriteError.NotOwned));
			Assert.That(Stored(foreign.Id).Data, Is.EqualTo("""{"count":1}"""));
			Assert.That(Stored(builtIn.Id).Data, Is.EqualTo("""{"label":"Mute"}"""));
			Assert.That(_mediator.Published.OfType<WidgetUpdatedNotification>(), Is.Empty);
		});
	}

	[Test]
	public async Task An_unknown_widget_is_refused_as_not_found()
	{
		var unknown = await _writer.WriteAsync(Owner, Guid.NewGuid().ToString(), Json("{}"));
		var malformed = await _writer.WriteAsync(Owner, "not-a-guid", Json("{}"));

		Assert.Multiple(() =>
		{
			Assert.That(unknown.Error, Is.EqualTo(WidgetDataWriteError.NotFound));
			Assert.That(malformed.Error, Is.EqualTo(WidgetDataWriteError.NotFound));
		});
	}

	[TestCase("""{"count":-1}""")]
	[TestCase("""{"count":"many"}""")]
	[TestCase("[1,2]")]
	public async Task Data_the_type_does_not_accept_is_refused_and_nothing_is_stored(string data)
	{
		var widget = Add(_typeId, """{"count":1}""");

		var result = await _writer.WriteAsync(Owner, widget.Id.ToString(), Json(data));

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(WidgetDataWriteError.InvalidData));
			Assert.That(result.Message, Is.Not.Empty);
			Assert.That(Stored(widget.Id).Data, Is.EqualTo("""{"count":1}"""));
			Assert.That(_mediator.Published.OfType<WidgetUpdatedNotification>(), Is.Empty);
		});
	}

	[Test]
	public async Task Data_over_the_size_limit_is_refused_and_nothing_is_stored()
	{
		var widget = Add(_typeId, """{"count":1}""");
		var large = JsonSerializer.Serialize(new { note = new string('x', ProtocolLimits.MaxWidgetDataBytes) });

		var result = await _writer.WriteAsync(Owner, widget.Id.ToString(), Json(large));

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(WidgetDataWriteError.TooLarge));
			Assert.That(Stored(widget.Id).Data, Is.EqualTo("""{"count":1}"""));
		});
	}

	[Test]
	public async Task A_provider_keeps_the_secrets_its_widget_references_but_cannot_add_one()
	{
		var held = Guid.NewGuid();
		var foreign = Guid.NewGuid();
		var stored = $$$"""{"token":{"$secret":"{{{held}}}"}}""";
		var widget = Add(_typeId, stored);

		var keeping = await _writer.WriteAsync(Owner,
			widget.Id.ToString(),
			Json($$$"""{"count":3,"token":{"$secret":"{{{held}}}"}}"""));
		var adding = await _writer.WriteAsync(Owner,
			widget.Id.ToString(),
			Json($$$"""{"count":4,"token":{"$secret":"{{{foreign}}}"}}"""));

		Assert.Multiple(() =>
		{
			Assert.That(keeping.Success, Is.True);
			Assert.That(adding.Error, Is.EqualTo(WidgetDataWriteError.InvalidData));
			Assert.That(SecretReferences.Extract(Stored(widget.Id).Data), Is.EqualTo(new[] { held }));
		});
	}

	[Test]
	public async Task A_colour_reference_is_stored_as_written_and_read_back_unresolved()
	{
		const string data = """{"count":1,"color":"{{ vars.accent }}"}""";
		var widget = Add(_typeId, """{"count":0}""");

		await _writer.WriteAsync(Owner, widget.Id.ToString(), Json(data));

		Assert.That(_reader.Read(Owner, widget.Id.ToString())?.Data.GetProperty("color").GetString(),
			Is.EqualTo("{{ vars.accent }}"));
	}

	[Test]
	public async Task An_integration_writes_through_its_own_widget_api_only_what_it_owns()
	{
		var own = Add(_typeId, """{"count":1}""");
		var foreign = Add("com.example.other::counter", """{"count":1}""");
		var api = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator(), _reader, _writer);
		var withoutWriter = new IntegrationWidgetApi(Owner, new WidgetApi(null!), new NoIconInvalidator(), _reader);

		var ownResult = await api.SetWidgetDataAsync(own.Id.ToString(), Json("""{"count":5}"""));
		var foreignResult = await api.SetWidgetDataAsync(foreign.Id.ToString(), Json("""{"count":5}"""));
		var unsupported = await withoutWriter.SetWidgetDataAsync(own.Id.ToString(), Json("""{"count":6}"""));

		Assert.Multiple(() =>
		{
			Assert.That(ownResult.Success, Is.True);
			Assert.That(foreignResult.Error, Is.EqualTo(WidgetDataWriteError.NotOwned));
			Assert.That(unsupported.Error, Is.EqualTo(WidgetDataWriteError.Unsupported));
			Assert.That(Stored(own.Id).Data, Is.EqualTo("""{"count":5}"""));
		});
	}

	private WidgetEntity Add(string type, string data)
	{
		var widget = new WidgetEntity
		{
			Id = Guid.NewGuid(),
			FolderId = _folderId,
			Type = type,
			PositionX = 0,
			PositionY = 0,
			Width = 1,
			Height = 1,
			Data = data
		};
		_cache.AddWidget(_folderId, widget);
		return widget;
	}

	private WidgetEntity Stored(Guid widgetId)
	{
		return _folders.GetAllFolders().SelectMany(folder => folder.Widgets).Single(widget => widget.Id == widgetId);
	}

	private static JsonElement Json(string text)
	{
		using var document = JsonDocument.Parse(text);
		return document.RootElement.Clone();
	}

	private sealed class NoIconInvalidator : IWidgetIconInvalidator
	{
		public void Invalidate(string ownerId, string actionId)
		{
		}
	}
}
