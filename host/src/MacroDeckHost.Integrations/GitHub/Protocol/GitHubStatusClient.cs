using System.Net;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal interface IGitHubStatusClient
{
	Task<GitHubResponse<GitHubStatusSummary>> GetSummaryAsync(CancellationToken cancellationToken);
}

internal sealed class GitHubStatusClient : IGitHubStatusClient
{
	public static readonly Uri SummaryUrl = new("https://www.githubstatus.com/api/v2/summary.json");

	public static readonly Uri StatusPage = new("https://www.githubstatus.com/");

	private static readonly Lazy<HttpClient> _shared = new(()
		=> IntegrationHttp.CreateClient(Timeout.InfiniteTimeSpan,
			handler => handler.AutomaticDecompression = DecompressionMethods.All));

	private readonly HttpClient _http;
	private readonly TimeSpan _timeout;

	public GitHubStatusClient()
		: this(_shared.Value, GitHubClient.RequestTimeout)
	{
	}

	internal GitHubStatusClient(HttpClient http, TimeSpan timeout)
	{
		_http = http;
		_timeout = timeout;
	}

	public async Task<GitHubResponse<GitHubStatusSummary>> GetSummaryAsync(CancellationToken cancellationToken)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_timeout);

		try
		{
			using var response = await _http.GetAsync(SummaryUrl, timeout.Token);
			if (!response.IsSuccessStatusCode)
			{
				throw new GitHubException(GitHubFailureKind.Unreachable,
					$"GitHub Status answered with HTTP {(int)response.StatusCode}.");
			}

			var text = await response.Content.ReadAsStringAsync(timeout.Token);
			using var document = JsonDocument.Parse(text);
			var root = document.RootElement;
			var status = GitHubJson.Property(root, "status");
			var summary = new GitHubStatusSummary
			{
				Indicator = GitHubJson.String(status, "indicator") ?? "none",
				Description = GitHubJson.String(status, "description"),
				UpdatedAt = GitHubJson.Date(GitHubJson.Property(root, "page"), "updated_at"),
				Components = GitHubList.From(GitHubJson.Array(root, "components")
					.Where(component => !GitHubJson.Bool(component, "group")
						&& GitHubJson.String(component, "name") is { } name
						&& !name.StartsWith("Visit ", StringComparison.Ordinal))
					.Select(component => new GitHubStatusComponent(GitHubJson.String(component, "id") ?? string.Empty,
						GitHubJson.String(component, "name") ?? string.Empty,
						GitHubJson.String(component, "status") ?? string.Empty))),
				Incidents = GitHubList.From(GitHubJson.Array(root, "incidents")
					.Select(incident => new GitHubStatusIncident
					{
						Id = GitHubJson.String(incident, "id") ?? string.Empty,
						Name = GitHubJson.String(incident, "name") ?? string.Empty,
						Status = GitHubJson.String(incident, "status") ?? string.Empty,
						Impact = GitHubJson.String(incident, "impact"),
						Url = GitHubJson.String(incident, "shortlink"),
						UpdatedAt = GitHubJson.Date(incident, "updated_at")
					}))
			};
			return new GitHubResponse<GitHubStatusSummary>(summary, response.Headers.Date);
		}
		catch (JsonException exception)
		{
			throw new GitHubException(GitHubFailureKind.Invalid,
				"GitHub Status sent an unreadable summary.",
				exception);
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new GitHubException(GitHubFailureKind.Timeout, "GitHub Status did not answer in time.", exception);
		}
		catch (HttpRequestException exception)
		{
			throw new GitHubException(GitHubFailureKind.Unreachable, "GitHub Status could not be reached.", exception);
		}
	}
}
