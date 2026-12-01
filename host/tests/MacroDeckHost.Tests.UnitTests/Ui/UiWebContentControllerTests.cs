using System.Net;
using System.Reflection;
using System.Security.Claims;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Auth;
using MacroDeckHost.Tests.UnitTests.Plugins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Tests.UnitTests.Ui;

[TestFixture]
public class UiWebContentControllerTests
{
	private const string PluginId = "com.example.device";
	private const string UiSessionId = "ui-session-1";
	private const string Owner = "device-owner";
	private const int PluginPort = 47811;

	private UiSessionRegistry _uiSessions = null!;
	private PluginSessionRegistry _pluginSessions = null!;

	[SetUp]
	public void SetUp()
	{
		_uiSessions = new UiSessionRegistry(TimeProvider.System);
		_pluginSessions = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
	}

	[TearDown]
	public void TearDown()
	{
		_uiSessions.Dispose();
	}

	[Test]
	public void Resolving_requires_an_admin()
	{
		var method = typeof(UiWebContentController).GetMethod(nameof(UiWebContentController.Resolve))!;

		Assert.That(method.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(AuthPolicies.Admin));
	}

	[Test]
	public async Task The_session_owner_on_this_computer_gets_the_providing_plugins_listener_port()
	{
		OpenUiSession(PluginId);
		await ConnectPluginAsync(PluginId, PluginPort);

		Assert.That(ListenerPortOf(Controller().Resolve(UiSessionId)), Is.EqualTo(PluginPort));
	}

	[Test]
	public async Task A_client_on_another_computer_learns_only_that_it_is_not_local()
	{
		OpenUiSession(PluginId);
		await ConnectPluginAsync(PluginId, PluginPort);

		var response = ResponseOf(Controller(remote: IPAddress.Parse("192.168.1.30")).Resolve(UiSessionId));

		Assert.Multiple(() =>
		{
			Assert.That(response.Local, Is.False);
			Assert.That(response.ListenerPort, Is.Null);
		});
	}

	[Test]
	public void An_unknown_session_on_this_computer_is_not_mistaken_for_a_remote_client()
	{
		Assert.That(Controller().Resolve("no-such-session"), Is.InstanceOf<NotFoundResult>());
	}

	[Test]
	public async Task A_caller_that_does_not_own_the_session_is_told_it_does_not_exist()
	{
		OpenUiSession(PluginId);
		await ConnectPluginAsync(PluginId, PluginPort);

		Assert.That(Controller("someone-else").Resolve(UiSessionId), Is.InstanceOf<NotFoundResult>());
	}

	[Test]
	public void A_surface_from_a_provider_without_a_plugin_session_has_no_page()
	{
		OpenUiSession("widget-config:built-in");

		Assert.That(ListenerPortOf(Controller().Resolve(UiSessionId)), Is.Null);
	}

	[Test]
	public async Task A_plugin_whose_session_reported_no_listener_has_no_page()
	{
		OpenUiSession(PluginId);
		await ConnectPluginAsync(PluginId, null);

		Assert.That(ListenerPortOf(Controller().Resolve(UiSessionId)), Is.Null);
	}

	[Test]
	public async Task A_dropped_plugin_session_no_longer_vouches_for_its_old_port()
	{
		OpenUiSession(PluginId);
		var sessionId = await ConnectPluginAsync(PluginId, PluginPort);
		_pluginSessions.Detach(sessionId, TimeProvider.System.GetUtcNow());

		Assert.That(ListenerPortOf(Controller().Resolve(UiSessionId)), Is.Null);
	}

	[Test]
	public async Task A_plugin_that_names_the_hosts_own_port_is_never_framed()
	{
		Assume.That(HostEndpoints.TryGetLoopbackPort(out var hostPort), Is.True);
		OpenUiSession(PluginId);
		await ConnectPluginAsync(PluginId, hostPort);

		Assert.That(ListenerPortOf(Controller().Resolve(UiSessionId)), Is.Null);
	}

	private void OpenUiSession(string providerId)
	{
		_uiSessions.Create(UiSessionId,
			providerId,
			new UiSurface { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive },
			Owner);
	}

	private async Task<string> ConnectPluginAsync(string pluginId, int? listenerPort)
	{
		var sessionId = Guid.NewGuid().ToString("D");
		await _pluginSessions.Create(new PluginSessionRecord
		{
			SessionId = sessionId,
			PluginId = pluginId,
			DisplayName = pluginId,
			Origin = PluginSessionOrigin.SelfRegistered,
			NegotiatedVersion = 3,
			ListenerPort = listenerPort,
			Capabilities = new Dictionary<string, CapabilityNegotiationResult>(),
			DeclaredCapabilities = [],
			State = PluginSessionState.Awaiting,
			CreatedAt = TimeProvider.System.GetUtcNow()
		});
		_pluginSessions.TryAttach(sessionId, new FakePluginConnection(), null);
		return sessionId;
	}

	private UiWebContentController Controller(string principal = Owner, IPAddress? remote = null)
	{
		var context = new DefaultHttpContext
		{
			User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthDefaults.DeviceClaim, principal)], "test")),
			Connection = { RemoteIpAddress = remote ?? IPAddress.Loopback },
			Request = { Host = new HostString("127.0.0.1", 5191) }
		};

		return new UiWebContentController(new UiWebContentResolver(_uiSessions, _pluginSessions))
		{
			ControllerContext = new ControllerContext { HttpContext = context }
		};
	}

	private static int? ListenerPortOf(IActionResult result)
	{
		var response = ResponseOf(result);
		Assert.That(response.Local, Is.True);
		return response.ListenerPort;
	}

	private static UiWebContentResponse ResponseOf(IActionResult result)
	{
		Assert.That(result, Is.InstanceOf<OkObjectResult>());
		return (UiWebContentResponse)((OkObjectResult)result).Value!;
	}
}
