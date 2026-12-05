using MacroDeck.Sdk.Links;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Transport.Messages.UiSessions;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.Ui.Sessions;

[TestFixture]
internal sealed class HostBrowserGrantTests : UiSessionFixture
{
	private const string ClientId = "client-a";
	private const string Pressing = "conn-pressing";
	private const string OtherProvider = "com.example.other";

	private static readonly Uri _page = new("https://example.atlassian.net/browse/MD-1");

	private RecordingUrlOpener _opener = null!;
	private HostBrowserService _browsers = null!;

	[SetUp]
	public void SetUpBrowser()
	{
		_opener = new RecordingUrlOpener();
		_browsers = new HostBrowserService(BrowserGrants, _opener);
	}

	[Test]
	public async Task A_press_on_a_web_client_lets_its_provider_open_exactly_one_page()
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		await SendAndWaitAsync(provider, sessionId, UiComponentEvents.Press);

		var first = await OpenAsync();
		var second = await OpenAsync();

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo(HostBrowserOpenResult.Opened));
			Assert.That(second, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_opener.Opened, Is.EqualTo(new[] { _page.AbsoluteUri }));
		});
	}

	[Test]
	public async Task A_press_on_a_device_dispatched_by_the_host_lets_its_provider_open_exactly_one_page()
	{
		var provider = AddProvider();
		var sessionId = await OpenAsync(provider, UiSessionModes.Shared);

		Assert.That(Broker.DispatchHostEvent(sessionId,
				new UiSessionEventCommand { NodeId = "root", Name = UiComponentEvents.Press }),
			Is.True);
		await WaitForEventsAsync(provider, 1);

		var first = await OpenAsync();
		var second = await OpenAsync();

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo(HostBrowserOpenResult.Opened));
			Assert.That(second, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_opener.Opened, Has.Count.EqualTo(1));
		});
	}

	[TestCase(UiComponentEvents.Reveal)]
	[TestCase(UiComponentEvents.PointerMove)]
	[TestCase(UiComponentEvents.PressStart)]
	public async Task An_event_that_is_not_a_discrete_user_action_lets_no_page_open(string eventName)
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		await SendAndWaitAsync(provider, sessionId, eventName);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await OpenAsync(), Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_opener.Opened, Is.Empty);
		});
	}

	[Test]
	public async Task A_web_connection_that_does_not_act_for_a_client_lets_no_page_open()
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		var request = new UiSendEventRequest
			{ SessionId = sessionId, NodeId = "root", Name = UiComponentEvents.Press };
		Assert.That(Broker.SendEvent(request, Pressing).Accepted, Is.True);
		await WaitForEventsAsync(provider, 1);

		Assert.That(await OpenAsync(), Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
	}

	[Test]
	public async Task A_page_is_only_opened_shortly_after_the_press()
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		await SendAndWaitAsync(provider, sessionId, UiComponentEvents.Press);
		Time.Now += UiEventOrigins.OpenUrlWindow + TimeSpan.FromSeconds(1);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await OpenAsync(), Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_opener.Opened, Is.Empty);
		});
	}

	[Test]
	public async Task A_press_on_one_providers_view_lets_no_other_provider_open_a_page()
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		await SendAndWaitAsync(provider, sessionId, UiComponentEvents.Press);

		var other = await _browsers.ForIntegration(OtherProvider).OpenAsync(_page);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(other, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(await OpenAsync(), Is.EqualTo(HostBrowserOpenResult.Opened));
		});
	}

	[Test]
	public async Task A_locked_computer_opens_no_page_even_right_after_a_press()
	{
		var (provider, sessionId) = await OpenAttachedAsync();
		await SendAndWaitAsync(provider, sessionId, UiComponentEvents.Press);
		_opener.Locked = true;

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await OpenAsync(), Is.EqualTo(HostBrowserOpenResult.HostLocked));
			Assert.That(_opener.Opened, Is.Empty);
		});
	}

	private Task<HostBrowserOpenResult> OpenAsync()
	{
		return _browsers.ForIntegration(ProviderId).OpenAsync(_page);
	}

	private async Task<(StubUiSessionProvider Provider, string SessionId)> OpenAttachedAsync()
	{
		var provider = AddProvider();
		var sessionId = await OpenAsync(provider, UiSessionModes.Shared);
		Assert.That(Attach(sessionId, Pressing).Accepted, Is.True);
		return (provider, sessionId);
	}

	private async Task SendAndWaitAsync(StubUiSessionProvider provider, string sessionId, string eventName)
	{
		var request = new UiSendEventRequest { SessionId = sessionId, NodeId = "root", Name = eventName };
		Assert.That(Broker.SendEvent(request, Pressing, ClientId).Accepted, Is.True);
		await WaitForEventsAsync(provider, 1);
	}

	private static Task WaitForEventsAsync(StubUiSessionProvider provider, int count)
	{
		return WaitForAsync(() => provider.Events.Count >= count, "The provider never received the event.");
	}
}
