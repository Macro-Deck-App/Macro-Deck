using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Plugin.Hosting.Capabilities;
using MacroDeck.Plugin.Hosting.Capabilities.Actions;
using MacroDeck.Plugin.Hosting.Localization;
using MacroDeck.Plugin.Hosting.Tests.UnitTests.Support;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeck.Sdk.MusicPlayer.Actions;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class MusicPlayerLaunchActionHostingTests
{
	private const string PluginId = "com.example.systemmedia";

	private static ServiceProvider _services = null!;

	[OneTimeSetUp]
	public static void OneTimeSetUp()
	{
		_services = new ServiceCollection()
			.AddSingleton<IHostInvoker>(new HostInvoker(new PluginConnectionState(),
				TimeProvider.System,
				Serilog.Core.Logger.None))
			.BuildServiceProvider();
	}

	[OneTimeTearDown]
	public static void OneTimeTearDown()
	{
		_services.Dispose();
	}

	[SetUp]
	public void SetUp()
	{
		PluginText.Use(new LocalizationCatalog(LocalizationScope.ForPlugin(PluginId),
			"en",
			new Dictionary<string, IReadOnlyDictionary<string, string>>
			{
				["en"] = new Dictionary<string, string> { ["Name"] = "System Media" }
			}));
	}

	[TearDown]
	public void TearDown()
	{
		PluginText.Negotiated(ProtocolVersions.Minimum);
	}

	[Test]
	public async Task The_host_learns_that_start_and_play_starts_programs()
	{
		PluginText.Negotiated(ProtocolVersions.LocalizedDescriptors);
		var handler = Handler(new FailingLaunchPlayer());

		var result = await handler.InvokeAsync(Invocation("describe"), CancellationToken.None);

		var descriptor = result.Data!.Value.Deserialize<ActionCatalogPayload>(PluginProtocolJson.Options)!
			.Actions
			.Single(action => action.LocalId == "launch-and-play");
		Assert.That(descriptor.RiskCategory, Is.EqualTo("programs"));
	}

	[Test]
	public async Task A_failed_start_reaches_the_host_as_readable_text()
	{
		PluginText.Negotiated(ProtocolVersions.LocalizedDescriptors);
		var handler = Handler(new FailingLaunchPlayer());

		var result = await handler.InvokeAsync(Invocation("execute",
				new { parameters = new Dictionary<string, object> { ["instance"] = "music" } }),
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Error!.Code, Is.EqualTo(ActionErrorCodes.ProviderError));
			Assert.That(result.Error!.Message, Is.EqualTo("The player could not be started."));
		});
	}

	[Test]
	public void The_declared_name_is_readable_text()
	{
		var handler = Handler(new FailingLaunchPlayer());

		var declared = handler.DeclareCapabilities().Single(capability => capability.LocalId == "launch-and-play");

		Assert.That(declared.DisplayName, Is.EqualTo("Start and play"));
	}

	private static ActionsCapabilityHandler Handler(IMusicPlayer player)
	{
		var action = MusicPlayerActions.LaunchAndPlay(id => id == "music" ? player : null,
			() => [new MusicPlayerInstance("music", "Music")]);
		return new ActionsCapabilityHandler([new TestIntegration(action)]);
	}

	private static CapabilityInvocation Invocation(string operation, object? arguments = null)
	{
		return new CapabilityInvocation
		{
			Kind = CapabilityKinds.Actions,
			LocalId = "launch-and-play",
			Operation = operation,
			Arguments = arguments is null
				? null
				: JsonSerializer.SerializeToElement(arguments, PluginProtocolJson.Options),
			CorrelationId = "correlation",
			Services = _services
		};
	}

	private sealed class FailingLaunchPlayer : ILaunchableMusicPlayer
	{
		public Task LaunchAsync(CancellationToken cancellationToken = default)
		{
			throw new InvalidOperationException("The app is not installed.");
		}

		public Task<MusicPlayerState> GetStateAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(MusicPlayerState.Disconnected);
		}

		public Task<MusicPlayerArtwork?> GetArtworkAsync(
			string artworkId,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult<MusicPlayerArtwork?>(null);
		}

		public Task PlayAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task PauseAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task TogglePlayPauseAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task NextAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task PreviousAsync(CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SeekAsync(TimeSpan position, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetVolumeAsync(int volumePercent, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetShuffleAsync(bool enabled, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}

		public Task SetRepeatModeAsync(RepeatMode mode, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}
	}
}
