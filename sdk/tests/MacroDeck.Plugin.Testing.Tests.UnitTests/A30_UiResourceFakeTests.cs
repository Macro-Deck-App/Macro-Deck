using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Protocol.Assets;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Resources;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

/// <summary>
/// A30 - <see cref="FakeUiResourceRegistry" /> and the stub host enforce the rules Macro Deck enforces, so a
/// plugin's image code behaves the same against them as against a real host.
/// </summary>
[TestFixture]
public class A30UiResourceFakeTests
{
	private static readonly byte[] _first = [1, 2, 3];
	private static readonly byte[] _second = [4, 5, 6, 7];
	private static readonly string[] _photoOnly = ["photo"];

	[Test]
	public async Task Registering_a_name_again_replaces_its_bytes_and_keeps_its_id()
	{
		var registry = new FakeUiResourceRegistry();

		var first = await registry.RegisterAsync("photo", _first, "image/png");
		var second = await registry.RegisterAsync("photo", _second, "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(second.ResourceId, Is.EqualTo(first.ResourceId));
			Assert.That(second.ContentHash, Is.Not.EqualTo(first.ContentHash));
			Assert.That(registry.Resources["photo"].Content, Is.EqualTo(_second));
			Assert.That(registry.Resources, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task Exceeding_the_quota_is_refused_and_leaves_what_was_registered()
	{
		var registry = new FakeUiResourceRegistry { MaxTotalBytes = 5 };
		await registry.RegisterAsync("photo", _first, "image/png");

		var exception
			= await Assert.ThrowsAsync<UiResourceException>(() => registry.RegisterAsync("other", _second, "image/png"));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.ErrorCode, Is.EqualTo(UiResourceErrorCode.QuotaExceeded));
			Assert.That(registry.Resources.Keys, Is.EqualTo(_photoOnly));
		});
	}

	[Test]
	public async Task Removing_frees_the_quota_and_an_unknown_name_is_not_an_error()
	{
		var registry = new FakeUiResourceRegistry { MaxCount = 1 };
		await registry.RegisterAsync("photo", _first, "image/png");

		await registry.RemoveAsync("photo");
		await registry.RemoveAsync("never-registered");

		await Assert.DoesNotThrowAsync(() => registry.RegisterAsync("other", _second, "image/png"));
	}

	[Test]
	public async Task An_svg_is_accepted_and_kept_as_given()
	{
		var registry = new FakeUiResourceRegistry();

		var handle = await registry.RegisterAsync("logo", "<svg/>"u8.ToArray(), "image/svg+xml");

		Assert.That(handle.MediaType, Is.EqualTo("image/svg+xml"));
	}

	[TestCase("has.dot", "image/png")]
	[TestCase("photo", "text/html")]
	public void An_invalid_name_or_media_type_is_rejected_the_way_the_host_rejects_it(string name, string mediaType)
	{
		var registry = new FakeUiResourceRegistry();

		Assert.That(() => registry.RegisterAsync(name, _first, mediaType), Throws.ArgumentException);
	}

	[Test]
	public async Task Over_the_wire_the_stub_host_answers_a_registration_with_a_handle_for_the_uploaded_bytes()
	{
		var integration = new ImageIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		var builder = MacroDeckPlugin.CreatePlugin();
		builder.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();

		var handles = await integration.Registered.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Multiple(() =>
		{
			Assert.That(handles.First.ContentHash, Is.EqualTo(AssetContentHash.Compute(_first)));
			Assert.That(handles.First.ByteLength, Is.EqualTo(_first.Length));
			Assert.That(handles.Again, Is.EqualTo(handles.First));
		});
	}

	[Test]
	public async Task A_fake_plugin_icon_name_matches_case_insensitively_like_the_host()
	{
		var registry = new FakeUiResourceRegistry();
		var added = registry.AddPluginIcon("logos", "spotify", _first, "image/png");

		Assert.That(await registry.GetPluginIconAsync("logos", "Spotify"), Is.EqualTo(added));
	}

	[Test]
	public async Task A_fake_plugin_icon_is_answered_by_key_and_name_outside_the_quota()
	{
		var registry = new FakeUiResourceRegistry { MaxCount = 0 };
		var added = registry.AddPluginIcon("logos", "spotify", _first, "image/png");

		var handle = await registry.GetPluginIconAsync("logos", "spotify");

		Assert.Multiple(() =>
		{
			Assert.That(handle, Is.EqualTo(added));
			Assert.That(handle.ContentHash, Is.EqualTo(AssetContentHash.Compute(_first)));
			Assert.That(handle.MediaType, Is.EqualTo("image/png"));
			Assert.That(registry.Resources, Is.Empty);
		});
	}

	[Test]
	public async Task Replacing_a_fake_plugin_icon_keeps_its_id_and_changes_its_content_hash()
	{
		var registry = new FakeUiResourceRegistry();
		var first = registry.AddPluginIcon("logos", "spotify", _first, "image/png");
		registry.AddPluginIcon("logos", "spotify", _second, "image/png");

		var replaced = await registry.GetPluginIconAsync("logos", "spotify");

		Assert.Multiple(() =>
		{
			Assert.That(replaced.ResourceId, Is.EqualTo(first.ResourceId));
			Assert.That(replaced.ContentHash, Is.Not.EqualTo(first.ContentHash));
		});
	}

	[TestCase("logos", "deezer")]
	[TestCase("status", "spotify")]
	public async Task An_unknown_key_or_name_is_not_found(string key, string name)
	{
		var registry = new FakeUiResourceRegistry();
		registry.AddPluginIcon("logos", "spotify", _first, "image/png");

		var exception = await Assert.ThrowsAsync<UiResourceException>(() => registry.GetPluginIconAsync(key, name));

		Assert.That(exception!.ErrorCode, Is.EqualTo(UiResourceErrorCode.PluginIconNotFound));
	}

	[Test]
	public async Task Over_the_wire_the_stub_host_holds_no_bundled_icons()
	{
		var integration = new PluginIconIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		var builder = MacroDeckPlugin.CreatePlugin();
		builder.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();

		var exception = await integration.Failure.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.That(exception.ErrorCode, Is.EqualTo(UiResourceErrorCode.PluginIconNotFound));
	}

	[Test]
	public async Task A_fake_icon_is_answered_by_id_outside_the_quota()
	{
		var iconId = Guid.NewGuid();
		var registry = new FakeUiResourceRegistry { MaxCount = 0 };
		var added = registry.AddIcon(iconId, _first, "image/png");

		var handle = await registry.GetIconAsync(iconId);

		Assert.Multiple(() =>
		{
			Assert.That(handle, Is.EqualTo(added));
			Assert.That(handle.ContentHash, Is.EqualTo(AssetContentHash.Compute(_first)));
			Assert.That(handle.MediaType, Is.EqualTo("image/png"));
			Assert.That(registry.Resources, Is.Empty);
		});
	}

	[Test]
	public async Task Replacing_a_fake_icon_keeps_its_resource_id_and_changes_its_content_hash()
	{
		var iconId = Guid.NewGuid();
		var registry = new FakeUiResourceRegistry();
		var first = registry.AddIcon(iconId, _first, "image/png");
		registry.AddIcon(iconId, _second, "image/png");

		var replaced = await registry.GetIconAsync(iconId);

		Assert.Multiple(() =>
		{
			Assert.That(replaced.ResourceId, Is.EqualTo(first.ResourceId));
			Assert.That(replaced.ContentHash, Is.Not.EqualTo(first.ContentHash));
		});
	}

	[Test]
	public async Task An_unknown_icon_id_is_not_found()
	{
		var registry = new FakeUiResourceRegistry();
		registry.AddIcon(Guid.NewGuid(), _first, "image/png");

		var exception = await Assert.ThrowsAsync<UiResourceException>(() => registry.GetIconAsync(Guid.NewGuid()));

		Assert.That(exception!.ErrorCode, Is.EqualTo(UiResourceErrorCode.IconNotFound));
	}

	[Test]
	public async Task Over_the_wire_the_stub_host_holds_no_icons()
	{
		var integration = new IconByIdIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		var builder = MacroDeckPlugin.CreatePlugin();
		builder.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();

		var exception = await integration.Failure.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.That(exception.ErrorCode, Is.EqualTo(UiResourceErrorCode.IconNotFound));
	}

	[Test]
	public async Task Seeded_music_player_artwork_registers_under_the_plugins_name_and_counts_against_the_quota()
	{
		var registry = new FakeUiResourceRegistry();
		registry.AddMusicPlayerArtwork("net.example.jukebox::default", "cover-1", _first, "image/png");

		var handle = await registry.RegisterMusicPlayerArtworkAsync("cover", "net.example.jukebox::default", "cover-1");

		Assert.Multiple(() =>
		{
			Assert.That(handle!.ContentHash, Is.EqualTo(AssetContentHash.Compute(_first)));
			Assert.That(handle.MediaType, Is.EqualTo("image/png"));
			Assert.That(registry.Resources["cover"].Content, Is.EqualTo(_first));
		});
	}

	[Test]
	public async Task Music_player_artwork_nobody_seeded_is_null_and_registers_nothing()
	{
		var registry = new FakeUiResourceRegistry();
		registry.AddMusicPlayerArtwork("net.example.jukebox::default", "cover-1", _first, "image/png");

		var handle = await registry.RegisterMusicPlayerArtworkAsync("cover", "net.example.jukebox::default", "other");

		Assert.Multiple(() =>
		{
			Assert.That(handle, Is.Null);
			Assert.That(registry.Resources, Is.Empty);
		});
	}

	[Test]
	public async Task Music_player_artwork_past_the_quota_is_refused()
	{
		var registry = new FakeUiResourceRegistry { MaxCount = 0 };
		registry.AddMusicPlayerArtwork("net.example.jukebox::default", "cover-1", _first, "image/png");

		var exception = await Assert.ThrowsAsync<UiResourceException>(()
			=> registry.RegisterMusicPlayerArtworkAsync("cover", "net.example.jukebox::default", "cover-1"));

		Assert.That(exception!.ErrorCode, Is.EqualTo(UiResourceErrorCode.QuotaExceeded));
	}

	[TestCase("image/svg+xml", 3)]
	[TestCase("application/octet-stream", 3)]
	[TestCase("image/png", 2 * 1024 * 1024 + 1)]
	public async Task Music_player_artwork_a_real_host_would_refuse_is_a_permanent_failure(string mediaType, int length)
	{
		var registry = new FakeUiResourceRegistry();
		registry.AddMusicPlayerArtwork("net.example.jukebox::default", "cover-1", new byte[length], mediaType);

		var exception = await Assert.ThrowsAsync<UiResourceException>(()
			=> registry.RegisterMusicPlayerArtworkAsync("cover", "net.example.jukebox::default", "cover-1"));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.ErrorCode, Is.EqualTo(UiResourceErrorCode.Failed));
			Assert.That(registry.Resources, Is.Empty);
		});
	}

	[Test]
	public async Task Over_the_wire_the_stub_host_holds_no_music_player_artwork()
	{
		var integration = new MusicPlayerArtworkIntegration();
		await using var host = await MacroDeckTestHost.StartAsync();
		var builder = MacroDeckPlugin.CreatePlugin();
		builder.RegisterIntegration(_ => integration);
		await using var plugin = await host.HostAsync(builder);
		await host.WaitForSessionAsync();

		var handle = await integration.Handle.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.That(handle, Is.Null);
	}

	private sealed class MusicPlayerArtworkIntegration : IPluginIntegration
	{
		public TaskCompletionSource<UiResource?> Handle { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			try
			{
				Handle.TrySetResult(await context.UiResources
					.RegisterMusicPlayerArtworkAsync("cover", "net.example.jukebox::default", "cover-1"));
			}
			catch (Exception exception)
			{
				Handle.TrySetException(exception);
			}
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class IconByIdIntegration : IPluginIntegration
	{
		public TaskCompletionSource<UiResourceException> Failure { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			try
			{
				await context.UiResources.GetIconAsync(Guid.NewGuid());
				Failure.TrySetException(new AssertionException("The stub host answered an icon."));
			}
			catch (UiResourceException exception)
			{
				Failure.TrySetResult(exception);
			}
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class PluginIconIntegration : IPluginIntegration
	{
		public TaskCompletionSource<UiResourceException> Failure { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			try
			{
				await context.UiResources.GetPluginIconAsync("logos", "spotify");
				Failure.TrySetException(new AssertionException("The stub host answered a bundled icon."));
			}
			catch (UiResourceException exception)
			{
				Failure.TrySetResult(exception);
			}
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class ImageIntegration : IPluginIntegration
	{
		public TaskCompletionSource<(UiResource First, UiResource Again)> Registered { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IReadOnlyList<IActionDefinition> Actions => [];

		public async Task InitializeAsync(IIntegrationContext context)
		{
			try
			{
				var first = await context.UiResources.RegisterAsync("photo", _first, "image/png");
				var again = await context.UiResources.RegisterAsync("photo", _first, "image/png");
				Registered.TrySetResult((first, again));
			}
			catch (Exception exception)
			{
				Registered.TrySetException(exception);
			}
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}
}
