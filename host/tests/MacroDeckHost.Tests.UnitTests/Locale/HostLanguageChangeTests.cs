using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Locale;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Adb;
using MacroDeckHost.Tests.UnitTests.Plugins;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Locale;

[TestFixture]
public class HostLanguageChangeTests
{
	private const string PluginId = "com.example.locale";

	private FakeLocalizationPreferences _preferences = null!;
	private HostLocaleApi _locale = null!;
	private HostLocaleLanguageHandler _handler = null!;
	private PluginSessionRegistry _registry = null!;
	private FakePluginConnection _connection = null!;
	private HostStatePusher _pusher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_preferences = new FakeLocalizationPreferences { Culture = "de-DE" };
		var services = new ServiceCollection();
		services.AddSingleton<IAppPreferenceService>(_preferences);
		_locale = new HostLocaleApi(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
		_handler = new HostLocaleLanguageHandler(_locale);
		_registry = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		_connection = new FakePluginConnection();
		_pusher = new HostStatePusher(_registry,
			new FakeDeckNavigator(),
			new FakeScriptApi(),
			new FakeWidgetApi(),
			new StubEventBindingTracker(),
			new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None),
			new FakeAdbManager(),
			new FixedAdbAccessPolicy(PluginAdbAccess.NotEnabled),
			Serilog.Core.Logger.None,
			locale: _locale);

		await _registry.Create(new PluginSessionRecord
		{
			SessionId = "session-1",
			PluginId = PluginId,
			DisplayName = "Locale",
			Origin = PluginSessionOrigin.Managed,
			NegotiatedVersion = 1,
			Capabilities = new Dictionary<string, CapabilityNegotiationResult>(StringComparer.Ordinal),
			DeclaredCapabilities = [],
			State = PluginSessionState.Awaiting,
			CreatedAt = TimeProvider.System.GetUtcNow()
		});
		_registry.TryAttach("session-1", _connection, null);
	}

	[TearDown]
	public void TearDown()
	{
		_pusher.Dispose();
	}

	[Test]
	public async Task Registration_pushes_the_language_set_in_macro_deck()
	{
		await _pusher.PushAllAsync(PluginId);

		Assert.That(LocalePushes().Select(push => push.Culture), Is.EqualTo(new[] { "de-DE" }));
	}

	[Test]
	public async Task A_new_language_reaches_a_connected_plugin_with_a_higher_revision_and_a_time_format_save_does_not()
	{
		await _pusher.PushAllAsync(PluginId);

		await SaveAsync("de-DE");
		await SaveAsync("fr-FR");
		await WaitUntilAsync(() => LocalePushes().Count >= 2);
		await Task.Delay(50);

		var pushes = LocalePushes();
		Assert.Multiple(() =>
		{
			Assert.That(pushes.Select(push => push.Culture), Is.EqualTo(new[] { "de-DE", "fr-FR" }));
			Assert.That(pushes[1].Revision, Is.GreaterThan(pushes[0].Revision));
		});
	}

	[Test]
	public async Task An_in_process_integration_hears_each_new_language_once_until_it_is_released()
	{
		var integration = new InProcessLocaleApi(_locale, Serilog.Core.Logger.None);
		var heard = new List<string>();
		integration.LanguageChanged += (_, args) =>
		{
			lock (heard)
			{
				heard.Add(args.Language.Name);
			}
		};

		await SaveAsync("de-DE");
		await SaveAsync("it-IT");
		await WaitUntilAsync(() => heard.Count >= 1);
		integration.Dispose();
		await SaveAsync("es-ES");
		await Task.Delay(50);

		lock (heard)
		{
			Assert.That(heard, Is.EqualTo(new[] { "it-IT" }));
		}
	}

	[Test]
	public async Task A_throwing_in_process_handler_does_not_keep_the_language_from_the_others()
	{
		using var integration = new InProcessLocaleApi(_locale, Serilog.Core.Logger.None);
		var heard = 0;
		integration.LanguageChanged += (_, _) => throw new InvalidOperationException("boom");
		integration.LanguageChanged += (_, _) => Interlocked.Increment(ref heard);

		await SaveAsync("ko-KR");
		await WaitUntilAsync(() => Volatile.Read(ref heard) >= 1);

		Assert.That(Volatile.Read(ref heard), Is.EqualTo(1));
	}

	[Test]
	public async Task The_in_process_language_is_the_one_set_in_macro_deck()
	{
		using var integration = new InProcessLocaleApi(_locale, Serilog.Core.Logger.None);

		Assert.That((await integration.GetLanguageAsync()).Name, Is.EqualTo("de-DE"));
	}

	private async Task SaveAsync(string culture)
	{
		_preferences.Culture = culture;
		await _handler.Handle(new LocalizationCultureChangedNotification(culture, "en"), CancellationToken.None);
	}

	private List<LocaleStateDto> LocalePushes()
	{
		return _connection.Sent.ToList()
			.Where(envelope => envelope.Type == MessageTypes.HostState)
			.Select(envelope => envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!)
			.Where(payload => payload.Api == HostApis.Locale)
			.Select(payload => payload.Data!.Value.Deserialize<LocaleStateDto>(PluginProtocolJson.Options)!)
			.ToList();
	}

	private static async Task WaitUntilAsync(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (!condition() && DateTime.UtcNow < deadline)
		{
			await Task.Delay(10);
		}
	}
}
