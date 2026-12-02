using System.Text;
using MacroDeck.Plugin.Protocol.Assets;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Plugins.Assets;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Infrastructure.Rendering;
using MacroDeckHost.Tests.UnitTests.Plugins;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
public class PluginUiResourcesTests
{
	private const string PluginA = "com.example.photos";
	private const string PluginB = "com.example.other";

	private static readonly byte[] _first = [1, 2, 3];
	private static readonly byte[] _second = [4, 5, 6, 7];
	private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47];

	private PluginSessionRegistry _sessions = null!;
	private InMemoryPluginAssetCache _cache = null!;
	private PluginAssetReceiver _assets = null!;
	private UiResourceStore _store = null!;
	private PluginUiResources _resources = null!;
	private StubSvgRasterizer _rasterizer = null!;
	private Func<ReadOnlyMemory<byte>, SvgRasterization> _draw = null!;
	private int _assetIds;

	[SetUp]
	public void SetUp()
	{
		_sessions = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		_cache = new InMemoryPluginAssetCache();
		_assets = new PluginAssetReceiver(_cache);
		_store = new UiResourceStore();
		_draw = new SvgUiResourceRasterizer().Rasterize;
		_rasterizer = new StubSvgRasterizer(svg => _draw(svg));
		_resources = new PluginUiResources(_store, _assets, _sessions, _rasterizer);
	}

	[TearDown]
	public void TearDown()
	{
		_resources.Dispose();
	}

	[Test]
	public async Task Uploaded_bytes_registered_under_a_name_are_served_with_their_media_type()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, _first);

		var result = _resources.Register(PluginA, "s1", "photo", hash, "image/PNG");

		Assert.That(result.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		Assert.That(_store.TryGet(result.Resource!.ResourceId, out var served), Is.True);
		Assert.Multiple(() =>
		{
			Assert.That(served.Content.ToArray(), Is.EqualTo(_first));
			Assert.That(served.MediaType, Is.EqualTo("image/png"));
			Assert.That(result.Resource.ContentHash, Is.EqualTo(hash));
		});
	}

	[Test]
	public async Task Bytes_that_were_never_uploaded_ask_for_an_upload()
	{
		await StartSessionAsync(PluginA, "s1");

		var result = _resources.Register(PluginA, "s1", "photo", AssetContentHash.Compute(_first), "image/png");

		Assert.That(result.Outcome, Is.EqualTo(PluginUiResourceOutcome.UploadRequired));
	}

	[Test]
	public async Task Bytes_another_plugin_uploaded_cannot_be_registered()
	{
		await StartSessionAsync(PluginA, "s1");
		await StartSessionAsync(PluginB, "s2");
		var hash = Upload(PluginB, _first);

		var result = _resources.Register(PluginA, "s1", "photo", hash, "image/png");

		Assert.That(result.Outcome, Is.EqualTo(PluginUiResourceOutcome.UploadRequired));
	}

	[Test]
	public async Task Registering_a_name_again_replaces_the_bytes_under_the_same_id()
	{
		await StartSessionAsync(PluginA, "s1");
		var first = _resources.Register(PluginA, "s1", "photo", Upload(PluginA, _first), "image/png").Resource!;

		var second = _resources.Register(PluginA, "s1", "photo", Upload(PluginA, _second), "image/png").Resource!;

		_store.TryGet(second.ResourceId, out var served);
		Assert.Multiple(() =>
		{
			Assert.That(second.ResourceId, Is.EqualTo(first.ResourceId));
			Assert.That(second.ContentHash, Is.Not.EqualTo(first.ContentHash));
			Assert.That(served.Content.ToArray(), Is.EqualTo(_second));
		});
	}

	[Test]
	public async Task Content_registered_directly_is_served_and_replaced_under_the_same_id_like_an_upload()
	{
		await StartSessionAsync(PluginA, "s1");

		var first = _resources.RegisterContent(PluginA, "s1", "cover", _first, "image/webp").Resource!;
		var second = _resources.RegisterContent(PluginA, "s1", "cover", _second, "image/webp").Resource!;

		_store.TryGet(second.ResourceId, out var served);
		Assert.Multiple(() =>
		{
			Assert.That(second.ResourceId, Is.EqualTo(first.ResourceId));
			Assert.That(second.ContentHash, Is.EqualTo(AssetContentHash.Compute(_second)));
			Assert.That(served.Content.ToArray(), Is.EqualTo(_second));
		});
	}

	[Test]
	public async Task Content_registered_directly_counts_against_the_same_quota_as_an_upload()
	{
		await StartSessionAsync(PluginA, "s1");
		for (var index = 0; index < ProtocolLimits.MaxUiResourcesPerPlugin - 1; index++)
		{
			Assert.That(RegisterSmall(index).Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		}

		var last = _resources.RegisterContent(PluginA, "s1", "cover", _first, "image/png");
		var refused = _resources.RegisterContent(PluginA, "s1", "one-too-many", _second, "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(last.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
			Assert.That(refused.Outcome, Is.EqualTo(PluginUiResourceOutcome.QuotaExceeded));
		});
	}

	[Test]
	public async Task Content_registered_directly_is_released_when_the_session_is_replaced()
	{
		await StartSessionAsync(PluginA, "s1");
		var handle = _resources.RegisterContent(PluginA, "s1", "cover", _first, "image/png").Resource!;

		await StartSessionAsync(PluginA, "s2");
		_resources.RegisterContent(PluginA, "s2", "other", _second, "image/png");

		Assert.That(_store.TryGet(handle.ResourceId, out _), Is.False);
	}

	[Test]
	public async Task Content_over_the_resource_limit_or_of_an_unsupported_type_is_refused_without_registering()
	{
		await StartSessionAsync(PluginA, "s1");

		var tooLarge = _resources.RegisterContent(PluginA,
			"s1",
			"cover",
			new byte[ProtocolLimits.MaxUiResourceBytes + 1],
			"image/png");
		var svg = _resources.RegisterContent(PluginA, "s1", "cover", _first, "image/svg+xml");

		Assert.Multiple(() =>
		{
			Assert.That(tooLarge.Outcome, Is.EqualTo(PluginUiResourceOutcome.TooLarge));
			Assert.That(svg.Outcome, Is.EqualTo(PluginUiResourceOutcome.UnsupportedMediaType));
			Assert.That(_store.TryGet(PluginUiResources.OwnerId(PluginA) + ".cover", out _), Is.False);
		});
	}

	[Test]
	public async Task Content_registered_for_a_session_that_is_not_current_is_refused()
	{
		await StartSessionAsync(PluginA, "s2");

		var result = _resources.RegisterContent(PluginA, "s1", "cover", _first, "image/png");

		Assert.That(result.Outcome, Is.EqualTo(PluginUiResourceOutcome.SessionNotCurrent));
	}

	[Test]
	public async Task Registering_the_same_bytes_under_the_same_name_needs_no_new_upload()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, _first);
		var first = _resources.Register(PluginA, "s1", "photo", hash, "image/png").Resource;

		var again = _resources.Register(PluginA, "s1", "photo", hash, "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(again.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
			Assert.That(again.Resource, Is.EqualTo(first));
		});
	}

	[Test]
	public async Task Two_plugins_using_the_same_name_get_separate_resources()
	{
		await StartSessionAsync(PluginA, "s1");
		await StartSessionAsync(PluginB, "s2");

		var a = _resources.Register(PluginA, "s1", "photo", Upload(PluginA, _first), "image/png").Resource!;
		var b = _resources.Register(PluginB, "s2", "photo", Upload(PluginB, _second), "image/png").Resource!;

		_store.TryGet(a.ResourceId, out var servedA);
		Assert.Multiple(() =>
		{
			Assert.That(a.ResourceId, Is.Not.EqualTo(b.ResourceId));
			Assert.That(servedA.Content.ToArray(), Is.EqualTo(_first));
			Assert.That(a.ResourceId, Does.Not.StartWith("app.macro-deck."));
		});
	}

	[Test]
	public async Task A_plugin_past_its_resource_count_is_refused_and_keeps_what_it_had()
	{
		await StartSessionAsync(PluginA, "s1");
		for (var index = 0; index < ProtocolLimits.MaxUiResourcesPerPlugin; index++)
		{
			Assert.That(RegisterSmall(index).Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		}

		var refused = _resources.Register(PluginA, "s1", "one-too-many", Upload(PluginA, _second), "image/png");
		var replaced = _resources.Register(PluginA, "s1", "photo-0", Upload(PluginA, _second), "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(refused.Outcome, Is.EqualTo(PluginUiResourceOutcome.QuotaExceeded));
			Assert.That(replaced.Outcome,
				Is.EqualTo(PluginUiResourceOutcome.Registered),
				"replacing a name does not add to the count");
		});
	}

	[Test]
	public async Task A_plugin_past_its_byte_quota_is_refused_and_the_name_keeps_its_bytes()
	{
		await StartSessionAsync(PluginA, "s1");
		var perResource = ProtocolLimits.MaxUiResourceBytes;
		var fits = ProtocolLimits.MaxUiResourceBytesPerPlugin / perResource;
		for (var index = 0; index < fits; index++)
		{
			_resources.Register(PluginA,
				"s1",
				$"photo-{index}",
				Upload(PluginA, Filled(perResource, index)),
				"image/png");
		}

		var before = _resources
			.Register(PluginA, "s1", "photo-0", AssetContentHash.Compute(Filled(perResource, 0)), "image/png")
			.Resource;
		var refused = _resources.Register(PluginA, "s1", "extra", Upload(PluginA, _first), "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(refused.Outcome, Is.EqualTo(PluginUiResourceOutcome.QuotaExceeded));
			Assert.That(_store.TryGet(before!.ResourceId, out var kept), Is.True);
			Assert.That(kept.ContentHash, Is.EqualTo(before.ContentHash));
		});
	}

	[Test]
	public async Task Removing_a_resource_stops_serving_it_and_frees_its_share_of_the_quota()
	{
		await StartSessionAsync(PluginA, "s1");
		for (var index = 0; index < ProtocolLimits.MaxUiResourcesPerPlugin; index++)
		{
			RegisterSmall(index);
		}

		var removedId = RegisterSmall(0).Resource!.ResourceId;

		var removal = _resources.Remove(PluginA, "s1", "photo-0");
		var unknown = _resources.Remove(PluginA, "s1", "never-registered");
		var next = _resources.Register(PluginA, "s1", "new", Upload(PluginA, _first), "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(removal.Outcome, Is.EqualTo(PluginUiResourceOutcome.Removed));
			Assert.That(unknown.Outcome, Is.EqualTo(PluginUiResourceOutcome.Removed));
			Assert.That(_store.TryGet(removedId, out _), Is.False);
			Assert.That(next.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		});
	}

	[TestCase("has.dot", "image/png", PluginUiResourceOutcome.InvalidName)]
	[TestCase("", "image/png", PluginUiResourceOutcome.InvalidName)]
	[TestCase("photo", "text/html", PluginUiResourceOutcome.UnsupportedMediaType)]
	[TestCase("photo", "image/svg+xml", PluginUiResourceOutcome.MediaTypeMismatch)]
	[TestCase("photo", "image/jpeg", PluginUiResourceOutcome.MediaTypeMismatch)]
	public async Task An_unusable_registration_is_refused(
		string name,
		string mediaType,
		PluginUiResourceOutcome expected)
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, _first, "image/png");

		Assert.That(_resources.Register(PluginA, "s1", name, hash, mediaType).Outcome, Is.EqualTo(expected));
	}

	[Test]
	public async Task A_resumable_disconnect_keeps_the_resources()
	{
		await StartSessionAsync(PluginA, "s1");
		var handle = _resources.Register(PluginA, "s1", "photo", Upload(PluginA, _first), "image/png").Resource!;

		_sessions.Detach("s1", TimeProvider.System.GetUtcNow());

		Assert.That(_store.TryGet(handle.ResourceId, out _), Is.True);
	}

	[Test]
	public async Task Ending_the_plugin_session_releases_its_resources()
	{
		await StartSessionAsync(PluginA, "s1");
		var handle = _resources.Register(PluginA, "s1", "photo", Upload(PluginA, _first), "image/png").Resource!;

		await _sessions.TerminateForPlugin(PluginA, 1000, "stopped");

		Assert.That(_store.TryGet(handle.ResourceId, out _), Is.False);
	}

	[Test]
	public async Task A_registration_from_a_replaced_session_is_refused_and_takes_no_quota()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, _first);
		var old = _resources.Register(PluginA, "s1", "photo", hash, "image/png").Resource!;

		await StartSessionAsync(PluginA, "s2");
		var late = _resources.Register(PluginA, "s1", "late", Upload(PluginA, _second), "image/png");

		Assert.Multiple(() =>
		{
			Assert.That(late.Outcome, Is.EqualTo(PluginUiResourceOutcome.SessionNotCurrent));
			Assert.That(_store.TryGet(old.ResourceId, out _),
				Is.False,
				"the replaced session's resources are released");
			Assert.That(_store.TryGet(PluginUiResources.OwnerId(PluginA) + ".late", out _), Is.False);
		});
	}

	[Test]
	public void An_ui_resource_upload_is_not_written_to_the_shared_disk_cache()
	{
		var hash = Upload(PluginA, _first);

		Assert.That(_cache.TryRead(hash, out _, out _), Is.False);
	}

	[Test]
	public async Task An_uploaded_svg_is_served_as_a_png_drawn_from_it()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, Svg("red"), "image/svg+xml");

		var result = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");

		Assert.That(result.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		Assert.That(_store.TryGet(result.Resource!.ResourceId, out var served), Is.True);
		Assert.Multiple(() =>
		{
			Assert.That(served.MediaType, Is.EqualTo("image/png"));
			Assert.That(served.Content.Span[..4].ToArray(), Is.EqualTo(_pngSignature));
			Assert.That(result.Resource.MediaType, Is.EqualTo("image/png"));
			Assert.That(result.Resource.ContentHash, Is.EqualTo(served.ContentHash));
		});
	}

	[Test]
	public async Task The_same_svg_registered_again_answers_the_existing_handle_without_an_upload()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, Svg("red"), "image/svg+xml");
		var first = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");

		var repeat = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");

		Assert.Multiple(() =>
		{
			Assert.That(repeat.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
			Assert.That(repeat.Resource, Is.EqualTo(first.Resource));
			Assert.That(_rasterizer.Calls, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task An_svg_that_draws_the_same_picture_as_the_last_one_needs_no_upload_when_repeated()
	{
		await StartSessionAsync(PluginA, "s1");
		var a = Upload(PluginA, Svg("red"), "image/svg+xml");
		_resources.Register(PluginA, "s1", "logo", a, "image/svg+xml");
		var b = Upload(PluginA, Svg("red", "<!-- generated 12:00 -->"), "image/svg+xml");
		var second = _resources.Register(PluginA, "s1", "logo", b, "image/svg+xml");

		var repeat = _resources.Register(PluginA, "s1", "logo", b, "image/svg+xml");

		Assert.Multiple(() =>
		{
			Assert.That(repeat.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
			Assert.That(repeat.Resource, Is.EqualTo(second.Resource));
		});
	}

	[Test]
	public async Task A_refused_svg_is_reported_with_its_reason_and_its_upload_is_dropped()
	{
		await StartSessionAsync(PluginA, "s1");
		var hostile = Encoding.UTF8.GetBytes(
			"""<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8"><script>alert(1)</script></svg>""");
		var hash = Upload(PluginA, hostile, "image/svg+xml");

		var refused = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");
		var retry = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");

		Assert.Multiple(() =>
		{
			Assert.That(refused.Outcome, Is.EqualTo(PluginUiResourceOutcome.InvalidSvg));
			Assert.That(refused.Reason, Does.Contain("script"));
			Assert.That(retry.Outcome, Is.EqualTo(PluginUiResourceOutcome.UploadRequired));
		});
	}

	[Test]
	public async Task A_busy_rasterizer_asks_the_plugin_to_retry_later_and_the_upload_stays_for_the_retry()
	{
		await StartSessionAsync(PluginA, "s1");
		var hash = Upload(PluginA, Svg("red"), "image/svg+xml");
		var real = _draw;
		_draw = _ => SvgRasterization.Busy;

		var busy = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");
		_draw = real;
		var retry = _resources.Register(PluginA, "s1", "logo", hash, "image/svg+xml");

		Assert.Multiple(() =>
		{
			Assert.That(busy.Outcome, Is.EqualTo(PluginUiResourceOutcome.RateLimited));
			Assert.That(retry.Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		});
	}

	[Test]
	public async Task A_plugin_has_at_most_one_svg_being_drawn_at_a_time()
	{
		await StartSessionAsync(PluginA, "s1");
		var first = Upload(PluginA, Svg("red"), "image/svg+xml");
		var second = Upload(PluginA, Svg("blue"), "image/svg+xml");
		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new ManualResetEventSlim();
		var real = _draw;
		_draw = svg =>
		{
			entered.TrySetResult();
			release.Wait();
			return real(svg);
		};

		var drawing = Task.Run(() => _resources.Register(PluginA, "s1", "first", first, "image/svg+xml"));
		await entered.Task;
		var concurrent = _resources.Register(PluginA, "s1", "second", second, "image/svg+xml");
		release.Set();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(concurrent.Outcome, Is.EqualTo(PluginUiResourceOutcome.RateLimited));
			Assert.That((await drawing).Outcome, Is.EqualTo(PluginUiResourceOutcome.Registered));
		});
	}

	private static byte[] Svg(string fill, string extra = "")
	{
		return Encoding.UTF8.GetBytes($"""
									   <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10">
									   {extra}<rect width="10" height="10" fill="{fill}"/>
									   </svg>
									   """);
	}

	private async Task StartSessionAsync(string pluginId, string sessionId)
	{
		await _sessions.Create(new PluginSessionRecord
		{
			SessionId = sessionId,
			PluginId = pluginId,
			DisplayName = pluginId,
			Origin = PluginSessionOrigin.Managed,
			NegotiatedVersion = 3,
			Capabilities = new Dictionary<string, MacroDeck.Plugin.Protocol.Versioning.CapabilityNegotiationResult>(),
			DeclaredCapabilities = [],
			State = PluginSessionState.Awaiting,
			CreatedAt = TimeProvider.System.GetUtcNow()
		});
		_sessions.TryAttach(sessionId, new FakePluginConnection(), null);
	}

	private string Upload(string pluginId, byte[] bytes, string mimeType = "image/png")
	{
		var assetId = $"asset-{++_assetIds}";
		var hash = AssetContentHash.Compute(bytes);

		Assert.That(_assets.Begin(pluginId, assetId, AssetKinds.UiResource, mimeType, bytes.Length, hash).Accepted,
			Is.True);
		for (var offset = 0; offset < bytes.Length; offset += ProtocolLimits.MaxAssetChunkBytes)
		{
			var chunk = bytes.AsSpan(offset, Math.Min(ProtocolLimits.MaxAssetChunkBytes, bytes.Length - offset));
			Assert.That(_assets.Chunk(pluginId, assetId, offset / ProtocolLimits.MaxAssetChunkBytes, chunk).Accepted,
				Is.True);
		}

		Assert.That(_assets.Commit(pluginId, assetId).Accepted, Is.True);

		return hash;
	}

	private PluginUiResourceResult RegisterSmall(int index)
	{
		return _resources.Register(PluginA,
			"s1",
			$"photo-{index}",
			Upload(PluginA, [(byte)(index % 256), (byte)(index / 256)]),
			"image/png");
	}

	private static byte[] Filled(int length, int seed)
	{
		var bytes = new byte[length];
		bytes[0] = (byte)seed;
		bytes[1] = (byte)(seed >> 8);
		return bytes;
	}
}
