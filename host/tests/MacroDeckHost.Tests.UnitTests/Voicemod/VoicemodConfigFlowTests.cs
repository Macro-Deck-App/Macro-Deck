using MacroDeck.Sdk.ConfigFlow;
using MacroDeckHost.Integrations.Voicemod.Configuration;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

[TestFixture]
internal sealed class VoicemodConfigFlowTests
{
	private FakeVoicemodClient _client = null!;
	private VoicemodConfigFlow _flow = null!;

	[SetUp]
	public void SetUp()
	{
		_client = new FakeVoicemodClient();
		_flow = new VoicemodConfigFlow(() => _client);
	}

	[TearDown]
	public void TearDown()
	{
		_client.Dispose();
	}

	[Test]
	public async Task The_setup_asks_for_the_api_key_and_links_the_developer_portal()
	{
		var result = await _flow.StartAsync(NoOAuthConfigFlowContext.Instance, CancellationToken.None);

		Assert.That(result.NextStep!.Fields.Select(field => field.Name),
			Is.EqualTo(new[] { VoicemodConfigKeys.ClientKey }));
		Assert.That(result.NextStep.Links.Single().Url, Is.EqualTo(VoicemodConfigFlow.DeveloperPortalUrl));
	}

	[Test]
	public async Task An_empty_key_is_a_field_error_and_nothing_connects()
	{
		var result = await Submit("  ");

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
		Assert.That(result.FieldErrors!.Keys, Is.EqualTo(new[] { VoicemodConfigKeys.ClientKey }));
		Assert.That(_client.ClientKey, Is.Null);
	}

	[Test]
	public async Task A_key_voicemod_rejects_is_a_field_error()
	{
		_client.ConnectException = new VoicemodAuthenticationException(401);

		var result = await Submit("bad");

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
		Assert.That(result.FieldErrors!.Keys, Is.EqualTo(new[] { VoicemodConfigKeys.ClientKey }));
	}

	[Test]
	public async Task The_setup_cannot_finish_while_voicemod_is_not_running()
	{
		_client.ConnectException = new VoicemodUnavailableException("closed");

		var result = await Submit("key");

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
		Assert.That(result.ErrorMessage.IsEmpty, Is.False);
		Assert.That(result.FieldErrors, Is.Null.Or.Empty);
	}

	[Test]
	public async Task An_accepted_key_is_stored_as_a_secret_and_the_probe_connection_is_closed()
	{
		var result = await Submit(" key-123 ");

		Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
		Assert.That(_client.ClientKey, Is.EqualTo("key-123"));
		Assert.That(result.Values![VoicemodConfigKeys.ClientKey], Is.EqualTo(ConfigFlowValue.Secret("key-123")));
		Assert.That(_client.Disposed, Is.True);
	}

	private Task<ConfigFlowResult> Submit(string key)
	{
		return _flow.SubmitAsync(VoicemodConfigFlow.ApiKeyStepId,
			new Dictionary<string, object?> { [VoicemodConfigKeys.ClientKey] = key },
			NoOAuthConfigFlowContext.Instance,
			CancellationToken.None);
	}
}
