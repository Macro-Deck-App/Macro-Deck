using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.GitHub.Actions;

namespace MacroDeckHost.Integrations.GitHub;

public sealed partial class GitHubIntegration : IDynamicEventOptionsProvider
{
	public Task<DynamicOptionsResult> GetEventOptionsAsync(
		EventOptionsContext context,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(_triggers.Options(context));
	}

	void IGitHubActionTarget.WatchRun(string entryId, string repository, long runId)
	{
		_triggers.WatchRun(entryId, repository, runId);
	}
}
