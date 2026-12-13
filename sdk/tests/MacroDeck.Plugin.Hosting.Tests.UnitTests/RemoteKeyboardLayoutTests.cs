using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Input;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class RemoteKeyboardLayoutTests
{
	private const uint KeysymY = 0x79;
	private const uint KeysymZ = 0x7A;

	[Test]
	public void No_layout_is_known_before_the_host_pushes_one()
	{
		var layout = new RemoteKeyboardLayout(new HostStateCache(new PluginConnectionState()));

		Assert.That(layout.TryGetLinuxKeysym(21, out _), Is.False);
	}

	[Test]
	public void A_pushed_layout_answers_its_keysyms_and_a_newer_one_replaces_it()
	{
		var cache = new HostStateCache(new PluginConnectionState());
		var layout = new RemoteKeyboardLayout(cache);

		cache.Apply(Push(1, (21, KeysymY)));
		layout.TryGetLinuxKeysym(21, out var us);
		cache.Apply(Push(2, (21, KeysymZ)));
		layout.TryGetLinuxKeysym(21, out var german);

		Assert.Multiple(() =>
		{
			Assert.That(us, Is.EqualTo(KeysymY));
			Assert.That(german, Is.EqualTo(KeysymZ));
			Assert.That(NativeKeys.FromLinux(21, german), Is.EqualTo(KeyCode.Z));
			Assert.That(layout.TryGetLinuxKeysym(44, out _), Is.False);
		});
	}

	[Test]
	public void An_older_layout_arriving_after_a_newer_one_is_ignored()
	{
		var cache = new HostStateCache(new PluginConnectionState());
		var layout = new RemoteKeyboardLayout(cache);

		cache.Apply(Push(5, (21, KeysymZ)));
		cache.Apply(Push(4, (21, KeysymY)));

		Assert.That(layout.TryGetLinuxKeysym(21, out var keysym) ? keysym : 0, Is.EqualTo(KeysymZ));
	}

	[Test]
	public void An_empty_push_means_the_host_knows_no_layout_any_more()
	{
		var cache = new HostStateCache(new PluginConnectionState());
		var layout = new RemoteKeyboardLayout(cache);

		cache.Apply(Push(1, (21, KeysymZ)));
		cache.Apply(Push(2));

		Assert.That(layout.TryGetLinuxKeysym(21, out _), Is.False);
	}

	[Test]
	public void A_restarted_host_counting_from_one_again_replaces_the_layout_on_a_new_session()
	{
		var connection = new PluginConnectionState();
		var cache = new HostStateCache(connection);
		var layout = new RemoteKeyboardLayout(cache);

		cache.Apply(Push(7, (21, KeysymZ)));
		connection.RaiseConnected(false);
		cache.Apply(Push(1));

		Assert.That(layout.TryGetLinuxKeysym(21, out _), Is.False);
	}

	private static ProtocolEnvelope Push(long revision, params (int EvdevCode, uint Keysym)[] keys)
	{
		var state = new KeyboardLayoutStateDto
		{
			Revision = revision,
			LinuxKeys =
			[
				.. keys.Select(key => new KeyboardLayoutKeyDto { EvdevCode = key.EvdevCode, Keysym = key.Keysym })
			]
		};
		return new ProtocolEnvelope
		{
			Type = MessageTypes.HostState,
			Id = Guid.NewGuid().ToString(),
			Payload = JsonSerializer.SerializeToElement(new HostStatePayload
				{
					Api = HostApis.KeyboardLayout,
					Data = JsonSerializer.SerializeToElement(state, PluginProtocolJson.Options)
				},
				PluginProtocolJson.Options)
		};
	}
}
