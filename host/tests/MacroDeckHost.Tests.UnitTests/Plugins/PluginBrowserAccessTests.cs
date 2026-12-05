using System.Text.Json;
using MacroDeck.Plugin.Packaging.Manifest;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Adb;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class PluginBrowserAccessTests
{
	private const string PluginId = "com.example.tracker";
	private const string Page = "https://example.atlassian.net/browse/MD-1";

	[Test]
	public async Task An_installed_plugin_without_the_declaration_is_refused_and_told_it_cannot_open_pages()
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.Managed, [PluginPermissions.HostDesktopNotifications]);
		world.Grants.Grant(PluginId);

		var result = world.Open(Page);
		await world.Pusher.PushAllAsync(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(result.Error?.Code, Is.EqualTo(ProtocolErrorCodes.BrowserNotAllowed));
			Assert.That(world.Opener.Opened, Is.Empty);
			Assert.That(world.PushedSupport(), Is.EqualTo(new[] { false }));
		});
	}

	[Test]
	public async Task A_declaring_plugin_opens_one_page_per_interaction_and_is_told_why_it_may_not_open_more()
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.Managed, [PluginPermissions.HostBrowser]);
		world.Grants.Grant(PluginId);

		var first = world.Open(Page);
		var second = world.Open(Page);
		await world.Pusher.PushAllAsync(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(OutcomeOf(first), Is.EqualTo("Opened"));
			Assert.That(OutcomeOf(second), Is.EqualTo("OutsideInteraction"));
			Assert.That(world.Opener.Opened, Is.EqualTo(new[] { Page }));
			Assert.That(world.PushedSupport(), Is.EqualTo(new[] { true }));
		});
	}

	[Test]
	public async Task A_declaring_plugin_opens_nothing_outside_an_interaction()
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.Managed, [PluginPermissions.HostBrowser]);

		var withoutInteraction = world.Open(Page);
		world.Grants.Grant(PluginId);
		world.Time.Advance(UiEventOrigins.OpenUrlWindow + TimeSpan.FromSeconds(1));
		var afterTheWindow = world.Open(Page);

		Assert.Multiple(() =>
		{
			Assert.That(OutcomeOf(withoutInteraction), Is.EqualTo("OutsideInteraction"));
			Assert.That(OutcomeOf(afterTheWindow), Is.EqualTo("OutsideInteraction"));
			Assert.That(world.Opener.Opened, Is.Empty);
		});
	}

	[Test]
	public async Task A_locked_computer_opens_no_page_for_a_plugin()
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.Managed, [PluginPermissions.HostBrowser]);
		world.Grants.Grant(PluginId);
		world.Opener.Locked = true;

		Assert.That(OutcomeOf(world.Open(Page)), Is.EqualTo("HostLocked"));
	}

	[TestCase("javascript:alert(1)")]
	[TestCase("file:///etc/passwd")]
	[TestCase("not a url")]
	public async Task A_link_that_is_not_a_web_page_is_an_invalid_payload_and_spends_no_grant(string url)
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.Managed, [PluginPermissions.HostBrowser]);
		world.Grants.Grant(PluginId);

		var refused = world.Open(url);

		Assert.Multiple(() =>
		{
			Assert.That(refused.Error?.Code, Is.EqualTo(ProtocolErrorCodes.InvalidPayload));
			Assert.That(OutcomeOf(world.Open(Page)), Is.EqualTo("Opened"));
		});
	}

	[Test]
	public async Task A_self_registered_session_may_open_pages_without_a_declaration()
	{
		var world = await World.ConnectAsync(PluginSessionOrigin.SelfRegistered, null);
		world.Grants.Grant(PluginId);

		Assert.That(OutcomeOf(world.Open(Page)), Is.EqualTo("Opened"));
	}

	private static string? OutcomeOf(HostCallbackResult result)
	{
		Assert.That(result.Error, Is.Null);
		return result.Data?.Deserialize<BrowserOpenResultDto>(PluginProtocolJson.Options)?.Result;
	}

	private sealed class World
	{
		private World(IReadOnlyList<string>? permissions)
		{
			Grants = new HostBrowserGrants(Time);
			var policy = new PluginBrowserAccessPolicy(Sessions,
				new SingleInstalledPlugin(permissions),
				new FixedManifestReader(permissions));
			Callbacks = new PluginBrowserCallbacks(new HostBrowserService(Grants, Opener), policy);
			Pusher = new HostStatePusher(Sessions,
				new FakeDeckNavigator(),
				new FakeScriptApi(),
				new FakeWidgetApi(),
				new StubEventBindingTracker(),
				new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None),
				new FakeAdbManager(),
				new FixedAdbAccessPolicy(PluginAdbAccess.NotEnabled),
				Serilog.Core.Logger.None,
				browser: Callbacks);
		}

		public FakeTimeProvider Time { get; } = new();

		public RecordingUrlOpener Opener { get; } = new();

		public HostBrowserGrants Grants { get; }

		public PluginSessionRegistry Sessions { get; } = new(TimeProvider.System, Serilog.Core.Logger.None);

		public FakePluginConnection Connection { get; } = new();

		public PluginBrowserCallbacks Callbacks { get; }

		public HostStatePusher Pusher { get; }

		public static async Task<World> ConnectAsync(PluginSessionOrigin origin, IReadOnlyList<string>? permissions)
		{
			var world = new World(permissions);
			await world.Sessions.Create(new PluginSessionRecord
			{
				SessionId = "session-1",
				PluginId = PluginId,
				DisplayName = "Tracker",
				Origin = origin,
				NegotiatedVersion = 1,
				Capabilities = new Dictionary<string, CapabilityNegotiationResult>(StringComparer.Ordinal),
				DeclaredCapabilities = [],
				State = PluginSessionState.Awaiting,
				CreatedAt = TimeProvider.System.GetUtcNow()
			});
			world.Sessions.TryAttach("session-1", world.Connection, null);
			return world;
		}

		public HostCallbackResult Open(string url)
		{
			var payload = new HostInvokePayload
			{
				Api = HostApis.Browser,
				Operation = HostOperations.Browser.Open,
				Arguments = JsonSerializer.SerializeToElement(new BrowserOpenArguments { Url = url },
					PluginProtocolJson.Options)
			};

			return Callbacks.Admit(PluginId) ?? Callbacks.Execute(PluginId, payload);
		}

		public List<bool> PushedSupport()
		{
			return Connection.Sent.ToList()
				.Where(envelope => envelope.Type == MessageTypes.HostState)
				.Select(envelope => envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!)
				.Where(payload => payload.Api == HostApis.Browser)
				.Select(payload => payload.Data!.Value
					.Deserialize<BrowserStateDto>(PluginProtocolJson.Options)!.Supported)
				.ToList();
		}
	}

	private sealed class SingleInstalledPlugin(IReadOnlyList<string>? permissions) : IPluginInstallationCatalog
	{
		public IReadOnlyList<InstalledPlugin> Discover()
		{
			return [];
		}

		public bool TryResolveActive(string pluginId, out InstalledPluginVersion? version)
		{
			version = permissions is null
				? null
				: new InstalledPluginVersion
					{ Version = "1.0.0", VersionDirectory = "v", ManifestPath = "v/manifest.json" };
			return version is not null;
		}

		public void Invalidate()
		{
		}
	}

	private sealed class FixedManifestReader(IReadOnlyList<string>? permissions) : IPluginManifestReader
	{
		public PluginManifestReadResult Read(string manifestPath, string expectedPluginId, string expectedVersion)
		{
			return PluginManifestReadResult.Ok(new PluginManifest
			{
				ManifestVersion = 1,
				Id = expectedPluginId,
				Name = "Tracker",
				Version = expectedVersion,
				Entrypoints = new Dictionary<string, PluginEntrypoint>(),
				Permissions = permissions
			});
		}

		public PluginManifestReadResult ReadFromJson(
			string json,
			string? versionDirectory,
			string expectedPluginId,
			string expectedVersion)
		{
			throw new NotSupportedException();
		}
	}
}
