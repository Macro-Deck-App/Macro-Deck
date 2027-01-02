using System.Collections.Concurrent;
using System.Net;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Infrastructure.Announcements;
using MacroDeckHost.Infrastructure.Licensing;
using MacroDeckHost.Infrastructure.Plugins.Installation;
using MacroDeckHost.Infrastructure.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

[TestFixture]
[NonParallelizable]
public class PlatformAccessTokenTests
{
	private const string Token = "staging-token-value";
	private const string HeaderName = "x-staging-access-token";

	private string _dataDir = null!;
	private string? _previousDataDir;
	private ServiceProvider _provider = null!;
	private RecordingHandler _handler = null!;
	private CapturingLoggerProvider _logs = null!;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_handler = new RecordingHandler();
		_logs = new CapturingLoggerProvider();

		var services = new ServiceCollection();
		new Startup().ConfigureServices(services);
		services.AddSingleton(PlatformEnvironment.Resolve(BuildChannel.Development,
			name => name switch
			{
				"MACRO_DECK_PLATFORM_URL" => "https://platform.test/base",
				"MACRO_DECK_CONNECT_ISSUER" => "https://auth.test",
				"MACRO_DECK_CONNECT_CLIENT_ID" => "client-1",
				"MACRO_DECK_PLATFORM_ACCESS_TOKEN" => Token,
				_ => null
			}));
		services.ConfigureAll<HttpClientFactoryOptions>(options =>
			options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _handler));
		services.AddLogging(logging => logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(_logs));

		_provider = services.BuildServiceProvider();
	}

	[TearDown]
	public async Task TearDown()
	{
		await _provider.DisposeAsync();
		_handler.Dispose();
		_logs.Dispose();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);

		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[TestCase(StorePlatformClient.HttpClientName)]
	[TestCase(PlatformAnnouncementClient.HttpClientName)]
	[TestCase(PlatformLicenseClient.HttpClientName)]
	[TestCase(PlatformLicenseAccountClient.HttpClientName)]
	public async Task A_platform_client_sends_the_token_to_the_configured_platform_only(string clientName)
	{
		await Get(clientName, "https://platform.test/base/api/v1/store/ratings");
		await Get(clientName, "https://api.macro-deck.app/api/v1/store/ratings");
		await Get(clientName, "https://platform.test:8443/base/api/v1/store/ratings");
		await Get(clientName, "http://platform.test/base/api/v1/store/ratings");

		Assert.Multiple(() =>
		{
			Assert.That(_handler.Tokens, Is.EqualTo(new[] { Token, null, null, null }));
			Assert.That(_logs.Messages, Is.Not.Empty);
			Assert.That(_logs.Messages, Has.None.Contains(Token));
		});
	}

	[TestCase(AccountIdentityClient.HttpClientName)]
	[TestCase(AccountAvatarCache.HttpClientName)]
	[TestCase(StoreReviewAvatarProxy.HttpClientName)]
	[TestCase(GitHubRepositoryIssueClient.HttpClientName)]
	[TestCase(PluginArtifactAcquirer.HttpClientName)]
	public async Task No_other_client_ever_sends_the_token(string clientName)
	{
		await Get(clientName, "https://platform.test/base/api/v1/store/ratings");

		Assert.That(_handler.Tokens, Is.EqualTo(new string?[] { null }));
	}

	private async Task Get(string clientName, string url)
	{
		using var response = await _provider.GetRequiredService<IHttpClientFactory>()
			.CreateClient(clientName)
			.GetAsync(url);
	}

	private sealed class RecordingHandler : HttpMessageHandler
	{
		public List<string?> Tokens { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			Tokens.Add(request.Headers.TryGetValues(HeaderName, out var values) ? values.Single() : null);
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		}
	}

	private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
	{
		public ConcurrentQueue<string> Messages { get; } = new();

		public ILogger CreateLogger(string categoryName)
		{
			return this;
		}

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
		{
			return null;
		}

		public bool IsEnabled(LogLevel logLevel)
		{
			return true;
		}

		public void Log<TState>(
			LogLevel logLevel,
			EventId eventId,
			TState state,
			Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			Messages.Enqueue(formatter(state, exception));
		}

		public void Dispose()
		{
		}
	}
}
