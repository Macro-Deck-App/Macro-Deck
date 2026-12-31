using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Sdk.Tests.UnitTests.Links;

[TestFixture]
public class IntegrationContextHostBrowserCompatibilityTests
{
	[Test]
	public async Task A_context_written_before_the_host_browser_existed_still_builds_and_opens_nothing()
	{
		IIntegrationContext context = new ContextWrittenBeforeHostBrowser();
		var browser = context.Browser;

		var result = await browser.OpenAsync(new Uri("https://example.com/issue/1"));

		Assert.Multiple(() =>
		{
			Assert.That(browser.IsSupported, Is.False);
			Assert.That(result, Is.EqualTo(HostBrowserOpenResult.Unsupported));
		});
	}

	[TestCase("file:///etc/passwd")]
	[TestCase("javascript:alert(1)")]
	[TestCase("ftp://example.com/file")]
	public async Task The_unsupported_browser_still_rejects_a_link_that_is_not_a_web_page(string url)
	{
		await Assert.ThrowsAsync<ArgumentException>(() => UnsupportedHostBrowser.Instance.OpenAsync(new Uri(url)));
	}

	[Test]
	public async Task The_unsupported_browser_still_rejects_a_relative_or_missing_link_and_honours_cancellation()
	{
		var browser = UnsupportedHostBrowser.Instance;

		await Assert.MultipleAsync(async () =>
		{
			await Assert.ThrowsAsync<ArgumentException>(() => browser.OpenAsync(new Uri("/issue/1", UriKind.Relative)));
			await Assert.ThrowsAsync<ArgumentNullException>(() => browser.OpenAsync(null!));
			await Assert.ThrowsAsync<OperationCanceledException>(() =>
				browser.OpenAsync(new Uri("https://example.com"), new CancellationToken(true)));
		});
	}

	private sealed class ContextWrittenBeforeHostBrowser : IIntegrationContext
	{
		public IVariableApi Variables => throw new NotSupportedException();

		public IUserVariableApi UserVariables => throw new NotSupportedException();

		public IIntegrationConfig Config => throw new NotSupportedException();

		public IDeckNavigator Deck => throw new NotSupportedException();

		public IScriptApi Scripts => throw new NotSupportedException();

		public IWidgetApi Widgets => throw new NotSupportedException();

		public IEventPublisher Events => throw new NotSupportedException();

		public IUserNotifier Notifications => throw new NotSupportedException();
	}
}
