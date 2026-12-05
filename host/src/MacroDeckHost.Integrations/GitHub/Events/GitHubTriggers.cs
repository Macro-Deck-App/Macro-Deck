using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Events.Params;

namespace MacroDeckHost.Integrations.GitHub.Events;

internal sealed class GitHubTriggers : IDisposable
{
	private readonly GitHubHub _hub;
	private readonly GitHubDemandSet _demands;
	private readonly GitHubChangeTracker _tracker;
	private readonly Lock _sync = new();
	private readonly Lock _trackerSync = new();
	private readonly Lock _recomputeSync = new();

	private IEventPublisher? _publisher;
	private string _accountShape = string.Empty;

	public GitHubTriggers(GitHubHub hub, TimeProvider time)
	{
		_hub = hub;
		Time = time;
		_demands = new GitHubDemandSet(hub);
		_tracker = new GitHubChangeTracker(time);
		_hub.DataChanged += OnDataChanged;
		_hub.Changed += OnHubChanged;
	}

	public TimeProvider Time { get; }

	public void Attach(IEventPublisher? publisher)
	{
		IEventPublisher? previous;
		lock (_sync)
		{
			previous = _publisher;
			_publisher = publisher;
		}

		if (previous is not null)
		{
			previous.BindingsChanged -= Recompute;
		}

		if (publisher is not null)
		{
			publisher.BindingsChanged += Recompute;
		}

		Recompute();
	}

	public void Recompute()
	{
		IEventPublisher? publisher;
		lock (_sync)
		{
			publisher = _publisher;
		}

		var bindings = publisher?.GetBindings() ?? [];
		var events = new List<GitHubTriggerEvent>();
		lock (_recomputeSync)
		{
			var accounts = _hub.Accounts;
			var core = Demands(bindings, accounts).ToList();
			var cached = core.Select(key => (Key: key, Result: _hub.Result(key.EntryId, key.Demand)))
				.Where(entry => entry.Result is not null)
				.ToList();
			List<(string EntryId, GitHubDemand Demand)> wanted;
			lock (_trackerSync)
			{
				// A result cached before an identity change belongs to the previous account.
				var reset = _tracker.Accounts(accounts);
				_tracker.SetActive(core);
				foreach (var (key, result) in reset ? [] : cached)
				{
					events.AddRange(_tracker.Prime(key, result!, _hub.Find(key.EntryId)));
				}

				wanted = [.. core, .. _tracker.Extras];
			}

			_demands.Set(wanted);
		}

		foreach (var change in events)
		{
			Publish(change.EventId, change.Payload);
		}
	}

	public void WatchRun(string entryId, string repository, long runId)
	{
		bool added;
		lock (_trackerSync)
		{
			added = _tracker.WatchRun(entryId, repository, runId);
		}

		if (added)
		{
			Recompute();
		}
	}

	public DynamicOptionsResult Options(EventOptionsContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var accounts = _hub.Accounts;
		var selected
			= GitHubAccountSettings.Text(context.CurrentParameters.GetValueOrDefault(GitHubEventPayload.Account));
		var scoped = accounts.Where(account => string.IsNullOrEmpty(selected)
				|| string.Equals(account.EntryId, selected, StringComparison.Ordinal))
			.ToList();
		var options = context.ParameterName switch
		{
			GitHubEventPayload.Account => accounts.Select(account => Option(account.EntryId, account.Title)),
			GitHubEventPayload.Repository => scoped.SelectMany(account => account.Repositories)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Select(repository => Option(repository, repository)),
			GitHubEventPayload.Workflow => scoped.SelectMany(account => account.Workflows)
				.Select(workflow => GitHubTriggerDemands.WorkflowFile(workflow.Workflow))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Select(workflow => Option(workflow, workflow)),
			GitHubEventPayload.Assignee => scoped.Select(account => account.Login)
				.OfType<string>()
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Select(login => Option(login, login)),
			GitHubEventPayload.ReleaseType =>
			[
				Option(GitHubEventValues.Release, Params.ReleaseTypeRelease()),
				Option(GitHubEventValues.Prerelease, Params.ReleaseTypePrerelease())
			],
			GitHubEventPayload.Tool =>
			[
				Option(GitHubEventValues.Dependabot, Params.ToolDependabot()),
				Option(GitHubEventValues.CodeScanning, Params.ToolCodeScanning()),
				Option(GitHubEventValues.SecretScanning, Params.ToolSecretScanning())
			],
			GitHubEventPayload.Kind =>
			[
				Option(GitHubEventValues.Component, Params.KindComponent()),
				Option(GitHubEventValues.Incident, Params.KindIncident())
			],
			_ => []
		};
		return new DynamicOptionsResult { Options = [.. options], CacheSeconds = 0 };
	}

	public void Publish(string eventId, IReadOnlyDictionary<string, object?> payload)
	{
		IEventPublisher? publisher;
		lock (_sync)
		{
			publisher = _publisher;
		}

		publisher?.Publish(eventId, payload);
	}

	public void Dispose()
	{
		_hub.DataChanged -= OnDataChanged;
		_hub.Changed -= OnHubChanged;
		Attach(null);
		_demands.Dispose();
	}

	internal static IEnumerable<(string EntryId, GitHubDemand Demand)> Demands(
		IReadOnlyList<EventBinding> bindings,
		IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(bindings);
		ArgumentNullException.ThrowIfNull(accounts);

		return GitHubTriggerDemands.For(bindings, accounts);
	}

	private static ActionParameterOption Option(string value, LocalizedText label)
	{
		return new ActionParameterOption { Value = value, Label = label };
	}

	private static string Shape(IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return string.Join('\n',
			accounts.Select(account => string.Join('|',
				account.EntryId,
				account.Login,
				string.Join(',', account.Repositories),
				string.Join(',',
					account.Workflows.Select(workflow => workflow.Repository + "/" + workflow.Workflow)))));
	}

	private void OnHubChanged(object? sender, EventArgs args)
	{
		var accounts = _hub.Accounts;
		var shape = Shape(accounts);
		bool changed;
		lock (_trackerSync)
		{
			changed = _tracker.Accounts(accounts) || !string.Equals(shape, _accountShape, StringComparison.Ordinal);
			_accountShape = shape;
		}

		if (changed)
		{
			Recompute();
		}
	}

	private void OnDataChanged(object? sender, GitHubDataChangedEventArgs args)
	{
		IReadOnlyList<GitHubTriggerEvent> events;
		bool extrasChanged;
		var account = _hub.Find(args.EntryId);
		lock (_trackerSync)
		{
			events = _tracker.Observe(args, account, out extrasChanged);
		}

		foreach (var change in events)
		{
			Publish(change.EventId, change.Payload);
		}

		if (extrasChanged)
		{
			Recompute();
		}
	}
}
