using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text.Json;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Network;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Api;

[NonParallelizable]
public class SystemConnectionInfoEndpointTests
{
	private string _dataDir = null!;
	private string? _previousDataDir;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		var paths = new MacroDeckPaths();
		DatabaseMigrationHelper.MigrateDatabase(paths);
	}

	[TearDown]
	public void TearDown()
	{
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	private const int PublicHttpPort = 9100;
	private const int PublicHttpsPort = 9101;

	[Test]
	public async Task Connection_info_offers_one_plain_http_endpoint_per_address()
	{
		var endpoints = await GetEndpoints(PublicEndpointSet.HttpOnly(PublicHttpPort));

		Assert.Multiple(() =>
		{
			Assert.That(endpoints.Select(e => e.Port), Is.All.EqualTo(PublicHttpPort));
			Assert.That(endpoints.Select(e => e.Ssl), Is.All.False);
		});
	}

	[Test]
	public async Task Connection_info_offers_only_https_when_it_replaced_the_http_listener()
	{
		var endpoints = await GetEndpoints(PublicEndpointSet.HttpsReplacingHttp(PublicHttpPort));

		Assert.Multiple(() =>
		{
			Assert.That(endpoints.Select(e => e.Ssl), Is.All.True);
			Assert.That(endpoints.Select(e => e.Port), Is.All.EqualTo(PublicHttpPort));
		});
	}

	// An existing device that reads the first entry keeps reaching a listener it can actually use: it
	// has not installed the local certificate authority yet on the upgrade that turns HTTPS on.
	[Test]
	public async Task Connection_info_offers_both_endpoints_per_address_with_http_first()
	{
		var endpoints = await GetEndpoints(PublicEndpointSet.HttpAndHttps(PublicHttpPort, PublicHttpsPort));

		foreach (var perAddress in endpoints.GroupBy(e => e.Address))
		{
			var ordered = perAddress.ToList();
			Assert.Multiple(() =>
			{
				Assert.That(ordered, Has.Count.EqualTo(2), perAddress.Key);
				Assert.That(ordered[0].Ssl, Is.False, perAddress.Key);
				Assert.That(ordered[0].Port, Is.EqualTo(PublicHttpPort), perAddress.Key);
				Assert.That(ordered[1].Ssl, Is.True, perAddress.Key);
				Assert.That(ordered[1].Port, Is.EqualTo(PublicHttpsPort), perAddress.Key);
			});
		}
	}

	// A listener that failed to open must not be advertised: a QR-code scanner would otherwise be
	// sent at a port that answers nothing (issue #515).
	[Test]
	public async Task A_listener_that_did_not_open_contributes_no_endpoints()
	{
		var endpoints = await GetEndpoints(
			PublicEndpointSet.HttpAndHttps(PublicHttpPort, PublicHttpsPort).WithoutHttps());

		Assert.Multiple(() =>
		{
			Assert.That(endpoints.Select(e => e.Ssl), Is.All.False);
			Assert.That(endpoints.Any(e => e.Port == PublicHttpsPort), Is.False);
		});
	}

	[TestCase(true, false)]
	[TestCase(false, true)]
	public async Task Connection_info_reports_whether_any_public_listener_is_serving(
		bool publicListenerAvailable,
		bool expectedUnavailable)
	{
		var configured = PublicEndpointSet.HttpOnly(PublicHttpPort);
		using var host = await StartHost(publicListenerAvailable ? configured : configured.WithoutHttp());
		using var client = host.GetTestClient();

		var response = await client.GetAsync("/api/system/connection-info");
		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("publicListenerUnavailable").GetBoolean(), Is.EqualTo(expectedUnavailable));
			if (!publicListenerAvailable)
			{
				Assert.That(body.GetProperty("endpoints").GetArrayLength(), Is.Zero);
			}
		});

		await host.StopAsync();
	}

	[Test]
	public async Task Connection_info_carries_the_fingerprint_of_the_identity_key()
	{
		var identity = new FixedIdentity();
		using var host = await StartHost(PublicEndpointSet.HttpOnly(PublicHttpPort), identity);
		using var client = host.GetTestClient();

		var body = JsonElement.Parse(await client.GetStringAsync("/api/system/connection-info"));

		var hex = Convert.ToHexString(SHA256.HashData(identity.Point))[..24];
		var expected = string.Join(' ', hex.Chunk(4).Select(group => new string(group)));
		Assert.That(body.GetProperty("identityFingerprint").GetString(), Is.EqualTo(expected));
		await host.StopAsync();
	}

	[Test]
	public async Task Connection_info_reports_no_fingerprint_while_the_identity_key_is_unavailable()
	{
		using var host = await StartHost(PublicEndpointSet.HttpOnly(PublicHttpPort), new UnavailableIdentity());
		using var client = host.GetTestClient();

		var response = await client.GetAsync("/api/system/connection-info");
		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("identityFingerprint").ValueKind, Is.EqualTo(JsonValueKind.Null));
		});
		await host.StopAsync();
	}

	[Test]
	public async Task Connection_info_leaves_out_vpn_and_virtual_addresses_while_a_lan_address_exists()
	{
		var addresses = new FixedAddresses(Address("192.168.20.13", NetworkAdapterKind.Lan),
			Address("100.123.95.52", NetworkAdapterKind.Vpn),
			Address("172.27.48.1", NetworkAdapterKind.Virtual));

		var endpoints = await GetEndpoints(PublicEndpointSet.HttpOnly(PublicHttpPort), addresses);

		Assert.That(endpoints.Select(e => e.Address), Is.EqualTo(new[] { "192.168.20.13" }));
	}

	[Test]
	public async Task Connection_info_offers_a_vpn_address_when_it_is_the_only_one()
	{
		var addresses = new FixedAddresses(Address("100.123.95.52", NetworkAdapterKind.Vpn));

		var endpoints = await GetEndpoints(PublicEndpointSet.HttpOnly(PublicHttpPort), addresses);

		Assert.That(endpoints.Select(e => e.Address), Is.EqualTo(new[] { "100.123.95.52" }));
	}

	private static LocalInterfaceAddress Address(string address, NetworkAdapterKind kind)
	{
		return new LocalInterfaceAddress(IPAddress.Parse(address),
			string.Empty,
			kind.ToString(),
			kind.ToString(),
			NetworkInterfaceType.Ethernet,
			kind);
	}

	private static async Task<List<(string Address, int Port, bool Ssl)>> GetEndpoints(
		PublicEndpointSet configured,
		ILocalInterfaceAddressProvider? addresses = null)
	{
		using var host = await StartHost(configured, addresses: addresses);
		using var client = host.GetTestClient();

		var response = await client.GetAsync("/api/system/connection-info");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());
		var endpoints = body.GetProperty("endpoints")
			.EnumerateArray()
			.Select(e => (e.GetProperty("address").GetString()!,
				e.GetProperty("port").GetInt32(),
				e.GetProperty("ssl").GetBoolean()))
			.ToList();

		await host.StopAsync();

		Assume.That(endpoints, Is.Not.Empty, "no reachable IPv4 address on this machine");

		return endpoints;
	}

	private static async Task<IHost> StartHost(
		PublicEndpointSet publicEndpoints,
		IHostIdentityKeyProvider? identity = null,
		ILocalInterfaceAddressProvider? addresses = null)
	{
		var listenerState = new FakeHostListenerState { PublicEndpoints = publicEndpoints };

		return await new HostBuilder()
			.ConfigureWebHost(builder =>
			{
				builder.UseTestServer();
				builder.UseStartup<Startup>();
				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<IHostedService>();
					services.AddSingleton(Log.Logger);
					services.AddSingleton<IStartupFilter, LoopbackStartupFilter>();
					services.RemoveAll<StartupReadiness>();
					services.AddSingleton(CompletedStartupReadiness());
					services.RemoveAll<IHostListenerState>();
					services.AddSingleton<IHostListenerState>(listenerState);
					if (identity is not null)
					{
						services.RemoveAll<IHostIdentityKeyProvider>();
						services.AddSingleton(identity);
					}

					if (addresses is not null)
					{
						services.RemoveAll<ILocalInterfaceAddressProvider>();
						services.AddSingleton(addresses);
					}
				});
			})
			.StartAsync();
	}

	private static StartupReadiness CompletedStartupReadiness()
	{
		var readiness = new StartupReadiness();
		readiness.MarkCachesReady();
		readiness.MarkVariablesReady();
		return readiness;
	}

	private sealed class LoopbackStartupFilter : IStartupFilter
	{
		public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
		{
			return app =>
			{
				app.Use(async (context, nextMiddleware) =>
				{
					context.Connection.LocalPort = TestListenerPorts.Loopback;
					context.Request.Headers[LoopbackSecret.HeaderName] = TestListenerPorts.LoopbackSecret;
					context.Connection.RemoteIpAddress = IPAddress.Loopback;
					await nextMiddleware();
				});
				next(app);
			};
		}
	}

	private sealed class FixedAddresses(params LocalInterfaceAddress[] addresses) : ILocalInterfaceAddressProvider
	{
		public IReadOnlyList<LocalInterfaceAddress> GetInterfaceAddresses()
		{
			return addresses;
		}
	}

	private sealed class FixedIdentity : IHostIdentityKeyProvider
	{
		public byte[] Point { get; } = [0x04, .. RandomNumberGenerator.GetBytes(64)];

		public ValueTask<byte[]> GetPublicKey(CancellationToken cancellationToken = default)
		{
			return ValueTask.FromResult(Point);
		}

		public ValueTask<byte[]> Sign(byte[] message, CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class UnavailableIdentity : IHostIdentityKeyProvider
	{
		public ValueTask<byte[]> GetPublicKey(CancellationToken cancellationToken = default)
		{
			return ValueTask.FromException<byte[]>(new HostIdentityUnavailableException("unreadable"));
		}

		public ValueTask<byte[]> Sign(byte[] message, CancellationToken cancellationToken = default)
		{
			return ValueTask.FromException<byte[]>(new HostIdentityUnavailableException("unreadable"));
		}
	}
}
