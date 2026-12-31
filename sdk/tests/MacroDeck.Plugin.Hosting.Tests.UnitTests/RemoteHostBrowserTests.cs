using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Links;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class RemoteHostBrowserTests
{
	private static readonly Uri _page = new("https://example.atlassian.net/browse/MD-1");

	private RemoteIntegrationContextTests.RecordingHostInvoker _invoker = null!;
	private HostStateCache _cache = null!;

	[SetUp]
	public void SetUp()
	{
		_invoker = new RemoteIntegrationContextTests.RecordingHostInvoker();
		_cache = new HostStateCache(new PluginConnectionState());
	}

	[TearDown]
	public void TearDown()
	{
		_invoker.Dispose();
	}

	[Test]
	public async Task On_a_host_that_never_reports_the_browser_it_is_unsupported_and_nothing_is_sent()
	{
		var browser = new RemoteHostBrowser(_invoker, _cache, Serilog.Core.Logger.None);

		var result = await browser.OpenAsync(_page);

		Assert.Multiple(() =>
		{
			Assert.That(browser.IsSupported, Is.False);
			Assert.That(result, Is.EqualTo(HostBrowserOpenResult.Unsupported));
			Assert.That(_invoker.LastApi, Is.Null);
		});
	}

	[Test]
	public async Task Once_the_host_reports_support_a_page_goes_to_the_browser_api_and_its_answer_is_returned()
	{
		var browser = new RemoteHostBrowser(_invoker, _cache, Serilog.Core.Logger.None);
		Push(true);
		_invoker.NextResult = Answer("Opened");

		var result = await browser.OpenAsync(_page);

		Assert.Multiple(() =>
		{
			Assert.That(browser.IsSupported, Is.True);
			Assert.That(result, Is.EqualTo(HostBrowserOpenResult.Opened));
			Assert.That((_invoker.LastApi, _invoker.LastOperation), Is.EqualTo(("browser", "open")));
			Assert.That(_invoker.LastArguments, Is.EqualTo(new BrowserOpenArguments { Url = _page.AbsoluteUri }));
		});
	}

	[TestCase("HostLocked", HostBrowserOpenResult.HostLocked)]
	[TestCase("OutsideInteraction", HostBrowserOpenResult.OutsideInteraction)]
	[TestCase("Unsupported", HostBrowserOpenResult.Unsupported)]
	[TestCase("SomethingANewerHostSays", HostBrowserOpenResult.Unsupported)]
	public async Task A_refusal_the_host_answers_is_returned_as_a_result(string answer, HostBrowserOpenResult expected)
	{
		var browser = new RemoteHostBrowser(_invoker, _cache, Serilog.Core.Logger.None);
		Push(true);
		_invoker.NextResult = Answer(answer);

		Assert.That(await browser.OpenAsync(_page), Is.EqualTo(expected));
	}

	[Test]
	public async Task A_plugin_without_host_browser_is_told_it_is_not_allowed_even_though_support_is_reported_false()
	{
		var browser = new RemoteHostBrowser(Failing(ProtocolErrorCodes.BrowserNotAllowed, false),
			_cache,
			Serilog.Core.Logger.None);
		Push(false);

		var result = await browser.OpenAsync(_page);

		Assert.Multiple(() =>
		{
			Assert.That(browser.IsSupported, Is.False);
			Assert.That(result, Is.EqualTo(HostBrowserOpenResult.NotAllowed));
		});
	}

	[TestCase(ProtocolErrorCodes.RateLimited, HostBrowserOpenResult.Throttled)]
	[TestCase(ProtocolErrorCodes.CapabilityUnsupported, HostBrowserOpenResult.Unsupported)]
	[TestCase(ProtocolErrorCodes.Timeout, HostBrowserOpenResult.Unsupported)]
	public async Task A_failed_call_is_a_result_never_an_exception(string code, HostBrowserOpenResult expected)
	{
		var browser = new RemoteHostBrowser(Failing(code, code == ProtocolErrorCodes.RateLimited),
			_cache,
			Serilog.Core.Logger.None);
		Push(true);

		Assert.That(await browser.OpenAsync(_page), Is.EqualTo(expected));
	}

	[Test]
	public async Task A_link_that_is_not_a_web_page_or_a_cancelled_call_throws_without_asking_the_host()
	{
		var browser = new RemoteHostBrowser(_invoker, _cache, Serilog.Core.Logger.None);
		Push(true);

		await Assert.MultipleAsync(async () =>
		{
			await Assert.ThrowsAsync<ArgumentException>(() => browser.OpenAsync(new Uri("file:///etc/passwd")));
			await Assert.ThrowsAsync<OperationCanceledException>(() =>
				browser.OpenAsync(_page, new CancellationToken(true)));
			Assert.That(_invoker.LastApi, Is.Null);
		});
	}

	private static JsonElement Answer(string result)
	{
		return JsonSerializer.SerializeToElement(new BrowserOpenResultDto { Result = result },
			PluginProtocolJson.Options);
	}

	private static FailingHostInvoker Failing(string code, bool retryable)
	{
		return new FailingHostInvoker(new ProtocolError { Code = code, Message = "no", Retryable = retryable });
	}

	private void Push(bool supported)
	{
		_cache.Apply(new ProtocolEnvelope
		{
			Type = MessageTypes.HostState,
			Id = Guid.NewGuid().ToString(),
			Payload = JsonSerializer.SerializeToElement(new HostStatePayload
				{
					Api = HostApis.Browser,
					Data = JsonSerializer.SerializeToElement(new BrowserStateDto { Supported = supported },
						PluginProtocolJson.Options)
				},
				PluginProtocolJson.Options)
		});
	}

	private sealed class FailingHostInvoker(ProtocolError error) : IHostInvoker
	{
		public Task<JsonElement?> InvokeAsync(
			string api,
			string operation,
			object? arguments,
			CancellationToken cancellationToken)
		{
			return Task.FromException<JsonElement?>(HostInvocationException.From(error));
		}

		public bool TryComplete(ProtocolEnvelope result)
		{
			return false;
		}
	}
}
