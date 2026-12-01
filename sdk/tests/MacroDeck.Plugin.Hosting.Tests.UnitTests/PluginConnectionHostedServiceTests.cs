using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Handshake;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class PluginConnectionHostedServiceTests
{
	private static readonly PluginMetadata _metadata = new()
	{
		Id = "com.example.plugin",
		Name = "Example",
		Version = "1.2.3"
	};

	[Test]
	public void The_built_session_request_carries_the_plugins_configured_version()
	{
		var request = PluginConnectionHostedService.BuildSessionRequest([], _metadata, null);

		Assert.That(request.DeclaredVersion, Is.EqualTo("1.2.3"));
	}

	[Test]
	public void The_built_session_request_carries_the_sdk_usage_it_was_given()
	{
		var usage = new PluginSdkUsage
		{
			SdkVersion = "3.0.0",
			DeprecatedApis = ["M:MacroDeck.Sdk.Example.Old"],
			Truncated = true
		};

		var request = PluginConnectionHostedService.BuildSessionRequest([], _metadata, usage);

		Assert.Multiple(() =>
		{
			Assert.That(request.Sdk?.SdkVersion, Is.EqualTo("3.0.0"));
			Assert.That(request.Sdk?.DeprecatedApis, Is.EqualTo(new[] { "M:MacroDeck.Sdk.Example.Old" }));
			Assert.That(request.Sdk?.Truncated, Is.True);
		});
	}

	/// <summary>
	/// A plugin with nothing to report must send no SDK block at all rather than an empty one. The host
	/// reads an absent block as "unknown" and a present-but-empty deprecated-API list as "reported, and
	/// none used" - so sending an empty block here would claim a confirmation the plugin never made.
	/// </summary>
	[Test]
	public void The_built_session_request_omits_the_sdk_block_when_there_is_nothing_to_report()
	{
		var request = PluginConnectionHostedService.BuildSessionRequest([], _metadata, null);

		Assert.That(request.Sdk, Is.Null);
	}

	[Test]
	public void The_built_session_request_announces_that_it_reads_colour_script_inputs()
	{
		var request = PluginConnectionHostedService.BuildSessionRequest([], _metadata, null);

		Assert.That(request.HostApiFeatures, Does.Contain(Protocol.Callbacks.HostApiFeatures.ScriptInputColor));
	}

	[Test]
	public void The_built_session_request_announces_that_it_reads_resolved_binding_values()
	{
		var request = PluginConnectionHostedService.BuildSessionRequest([], _metadata, null);

		Assert.That(request.HostApiFeatures,
			Does.Contain(Protocol.Callbacks.HostApiFeatures.EventBindingResolvedValue));
	}

	[TestCase("http://127.0.0.1:5123", 5123)]
	[TestCase("http://localhost:5123", 5123)]
	public void A_loopback_http_listener_is_reported(string address, int expected)
	{
		Assert.That(PluginConnectionHostedService.LoopbackListenerPort([address]), Is.EqualTo(expected));
	}

	[TestCase("http://0.0.0.0:5123")]
	[TestCase("http://192.168.1.20:5123")]
	[TestCase("https://127.0.0.1:5123")]
	[TestCase("http://127.0.0.1:0")]
	[TestCase("http://[::1]:5123")]
	public void A_listener_the_host_could_not_frame_from_loopback_is_not_reported(string address)
	{
		Assert.That(PluginConnectionHostedService.LoopbackListenerPort([address]), Is.Null);
	}

	[Test]
	public void The_first_loopback_listener_wins_over_a_network_one_listed_before_it()
	{
		Assert.That(
			PluginConnectionHostedService.LoopbackListenerPort(["http://0.0.0.0:6000", "http://127.0.0.1:6001"]),
			Is.EqualTo(6001));
	}
}
