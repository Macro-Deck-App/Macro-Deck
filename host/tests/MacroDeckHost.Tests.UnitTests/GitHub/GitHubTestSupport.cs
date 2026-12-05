using System.Collections.Concurrent;
using System.Net;
using System.Text;
using MacroDeck.Sdk;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Tests.UnitTests.Jira;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

internal sealed record GitHubRecordedRequest(
	HttpMethod Method,
	string Path,
	string Query,
	string? Authorization,
	string? IfNoneMatch,
	string? ApiVersion,
	string? Body);

internal sealed class GitHubHttpHandler : HttpMessageHandler
{
	private readonly ConcurrentQueue<GitHubRecordedRequest> _requests = new();

	public Func<GitHubRecordedRequest, HttpResponseMessage> Respond { get; set; }
		= _ => Json(HttpStatusCode.NotFound, "{}");

	public IReadOnlyList<GitHubRecordedRequest> Requests => [.. _requests];

	public static HttpResponseMessage Json(
		HttpStatusCode status,
		string body,
		params (string Name, string Value)[] headers)
	{
		var response = new HttpResponseMessage(status)
		{
			Content = new StringContent(body, Encoding.UTF8, "application/json")
		};
		foreach (var (name, value) in headers)
		{
			response.Headers.TryAddWithoutValidation(name, value);
		}

		return response;
	}

	public IReadOnlyList<GitHubRecordedRequest> To(string path)
	{
		return [.. _requests.Where(request => request.Path == path)];
	}

	protected override async Task<HttpResponseMessage> SendAsync(
		HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
		var recorded = new GitHubRecordedRequest(request.Method,
			request.RequestUri!.AbsolutePath,
			request.RequestUri.Query,
			request.Headers.Authorization?.ToString(),
			Header(request, "If-None-Match"),
			Header(request, "X-GitHub-Api-Version"),
			body);
		_requests.Enqueue(recorded);
		return Respond(recorded);
	}

	private static string? Header(HttpRequestMessage request, string name)
	{
		return request.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;
	}
}

internal static class GitHubTestClients
{
	public const string ViewerJson = """
									 {"login":"octocat","id":1,"name":"Mona Lisa","avatar_url":"https://example.test/a.png",
									 "html_url":"https://github.com/octocat"}
									 """;

	public static GitHubClient Client(
		GitHubHttpHandler handler,
		TimeProvider? time = null,
		GitHubEndpoints? endpoints = null,
		string token = "test-token")
	{
		return new GitHubClient(endpoints ?? GitHubEndpoints.GitHubCom,
			token,
			new HttpClient(handler),
			TimeSpan.FromSeconds(5),
			time ?? TimeProvider.System);
	}
}

internal sealed class GitHubConfigContext(string? entryTitle) : IConfigFlowEntryContext
{
	public IOAuthSession OAuth => throw new NotSupportedException();

	public string? EntryTitle { get; } = entryTitle;
}

internal sealed class FakeDeviceFlowClient : IGitHubDeviceFlowClient
{
	private int _codes;

	public Queue<GitHubDevicePoll> Polls { get; } = new();

	public List<string> RequestedScopes { get; } = [];

	public List<string> RequestedClientIds { get; } = [];

	public int PollCount { get; private set; }

	public Task<GitHubDeviceCode> RequestCodeAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string scopes,
		CancellationToken cancellationToken)
	{
		_codes++;
		RequestedScopes.Add(scopes);
		RequestedClientIds.Add(clientId);
		return Task.FromResult(new GitHubDeviceCode("device-" + _codes,
			"ABCD-000" + _codes,
			"https://github.com/login/device",
			TimeSpan.FromMinutes(15),
			TimeSpan.FromSeconds(5)));
	}

	public Task<GitHubDevicePoll> PollAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string deviceCode,
		CancellationToken cancellationToken)
	{
		PollCount++;
		return Task.FromResult(Polls.Count > 0
			? Polls.Dequeue()
			: new GitHubDevicePoll(GitHubDevicePollStatus.Pending));
	}
}

internal sealed class FakeGitHubEventPublisher : IEventPublisher
{
	private readonly ConcurrentQueue<(string EventId, IReadOnlyDictionary<string, object?>? Payload)> _published
		= new();

	public event Action? BindingsChanged;

	public List<EventBinding> Bindings { get; } = [];

	public IReadOnlyList<(string EventId, IReadOnlyDictionary<string, object?>? Payload)> Published => [.. _published];

	public void Publish(string eventId, IReadOnlyDictionary<string, object?>? parameters = null)
	{
		_published.Enqueue((eventId, parameters));
	}

	public IReadOnlyList<EventBinding> GetBindings()
	{
		return [.. Bindings];
	}

	public void RaiseBindingsChanged()
	{
		BindingsChanged?.Invoke();
	}
}

internal sealed class FakeGitHubContext : IIntegrationContext, IIntegrationConfig
{
	private readonly List<ConfigEntrySnapshot> _entries = [];
	private readonly Dictionary<(Guid EntryId, string Key), string?> _strings = [];
	private readonly Dictionary<(Guid EntryId, string Key), string> _secrets = [];

	public IIntegrationConfig Config => this;

	public FakeJiraVariables OwnVariables { get; } = new();

	public IVariableApi Variables => OwnVariables;

	public FakeHostBrowser OwnBrowser { get; } = new();

	public IHostBrowser Browser => OwnBrowser;

	public IUiResourceRegistry UiResources { get; } =
		new BuiltInUiResources(GitHubIntegration.IntegrationId, new UiResourceStore(), typeof(GitHubIntegration));

	public FakeGitHubEventPublisher OwnEvents { get; } = new();

	public IEventPublisher Events => OwnEvents;

	public IUserVariableApi UserVariables => throw new NotSupportedException();

	public IDeckNavigator Deck => throw new NotSupportedException();

	public IScriptApi Scripts => throw new NotSupportedException();

	public IWidgetApi Widgets => throw new NotSupportedException();

	public IUserNotifier Notifications => throw new NotSupportedException();

	public Guid AddEntry(string title, string key, string token, IReadOnlyDictionary<string, string?>? values = null)
	{
		var entryId = Guid.NewGuid();
		_entries.Add(new ConfigEntrySnapshot(entryId, title));
		_strings[(entryId, GitHubConfigKeys.VariableKey)] = key;
		_strings[(entryId, GitHubConfigKeys.Login)] = "octocat";
		_strings[(entryId, GitHubConfigKeys.TokenKind)] = GitHubTokenKinds.Serialize(GitHubTokenKinds.Detect(token));
		_secrets[(entryId, GitHubConfigKeys.Token)] = token;

		foreach (var (name, value) in values ?? new Dictionary<string, string?>())
		{
			_strings[(entryId, name)] = value;
		}

		return entryId;
	}

	public Task<IReadOnlyList<ConfigEntrySnapshot>> GetEntriesAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<ConfigEntrySnapshot>>([.. _entries]);
	}

	public Task<string?> GetStringAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(_strings.GetValueOrDefault((entryId, key)));
	}

	public Task<string?> GetSecretAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<string?>(_secrets.GetValueOrDefault((entryId, key)));
	}

	public Task SetStringAsync(Guid entryId, string key, string? value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task SetSecretAsync(Guid entryId, string key, string value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}
}
