using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Config = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Config;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class GitHubActionException(ActionResult result) : Exception
{
	public ActionResult Result { get; } = result;
}

internal sealed class GitHubActionRun(
	IGitHubActionTarget target,
	GitHubAccountSnapshot? account,
	ActionExecutionContext context)
{
	public GitHubAccountSnapshot? Account => account;

	public GitHubEndpoints Endpoints => account?.Endpoints ?? GitHubEndpoints.GitHubCom;

	public ActionExecutionContext Context => context;

	public CancellationToken CancellationToken => context.CancellationToken;

	public object? Value(string name)
	{
		return context.Parameters.GetValueOrDefault(name);
	}

	public string? Text(string name)
	{
		return GitHubActionValues.Text(Value(name));
	}

	public string Repository()
	{
		return GitHubUrls.NormalizeRepository(Text(GitHubAction.RepositoryParameter))
			?? throw GitHubAction.Invalid(ActionErrors.EnterRepository());
	}

	public string EntryId()
	{
		return account?.EntryId
			?? throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.NotConfigured,
				ActionErrors.NoAccount()));
	}

	public IGitHubClient Client()
	{
		var entryId = EntryId();
		if (account!.Connection == GitHubConnection.Unauthorized)
		{
			throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.ProviderRejected,
				GitHubText.Failure(GitHubFailureKind.Unauthorized)));
		}

		return target.ClientFor(entryId)
			?? throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.NotFound,
				ActionErrors.AccountNotFound()));
	}
}

internal abstract class GitHubAction : IDynamicOptionsActionDefinition
{
	public const string AccountParameter = "account";

	public const string RepositoryParameter = "repository";

	public const string WorkflowParameter = "workflow";

	private static readonly DynamicOptionsResult _noOptions = new() { Options = [], CacheSeconds = 0 };

	protected GitHubAction(
		string id,
		LocalizedText name,
		LocalizedText description,
		IGitHubActionTarget target,
		IReadOnlyList<ActionParameter> parameters)
	{
		Id = id;
		Name = name;
		Description = description;
		Target = target;
		Parameters =
		[
			new ActionParameter
			{
				Name = AccountParameter,
				Type = ActionParameterType.DynamicChoice,
				DynamicOptions = true,
				Label = Common.Account(),
				Description = Params.AccountDescription(),
				Placeholder = Common.FirstAccount(),
				LiteralOnly = true
			},
			.. parameters
		];
	}

	public string Id { get; }

	public LocalizedText Name { get; }

	public LocalizedText Description { get; }

	public IReadOnlyList<ActionParameter> Parameters { get; }

	protected IGitHubActionTarget Target { get; }

	protected virtual bool Writes => false;

	public IActionExecutor CreateExecutor()
	{
		return new Executor(this);
	}

	public async Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(context);

		var accounts = Target.Accounts;
		if (context.ParameterName == AccountParameter)
		{
			return new DynamicOptionsResult
			{
				Options =
				[
					.. accounts.Select(account => new ActionParameterOption
					{
						Value = account.EntryId,
						Label = account.Title
					})
				],
				CacheSeconds = 0
			};
		}

		var account = Account(accounts,
			GitHubActionValues.Text(context.CurrentParameters.GetValueOrDefault(AccountParameter)));
		if (account is null)
		{
			return _noOptions;
		}

		var repository = GitHubUrls.NormalizeRepository(
			GitHubActionValues.Text(context.CurrentParameters.GetValueOrDefault(RepositoryParameter)));
		switch (context.ParameterName)
		{
			case RepositoryParameter:
				return Options(account.Repositories.Select(name => (name, name)));
			case WorkflowParameter when repository is not null:
				return Options(await WorkflowsAsync(account, repository, cancellationToken));
			default:
				return _noOptions;
		}
	}

	internal static ActionParameter LiteralChoice(
		string name,
		IReadOnlyList<ActionParameterOption> options,
		LocalizedText label,
		string defaultValue)
	{
		return new ActionParameter
		{
			Name = name,
			Type = ActionParameterType.Choice,
			Options = options,
			Label = label,
			DefaultValue = defaultValue,
			Required = true,
			LiteralOnly = true
		};
	}

	internal static ActionParameter Repository(bool required = true)
	{
		return ActionParameter.Autocomplete(RepositoryParameter,
			Config.RepositoryItemLabel(),
			Params.RepositoryDescription(),
			placeholder: Params.RepositoryPlaceholder(),
			required: required);
	}

	internal static ActionParameter Workflow(bool required)
	{
		return ActionParameter.Autocomplete(WorkflowParameter,
			Config.WorkflowFileLabel(),
			required ? Config.WorkflowFileDescription() : Params.WorkflowOptionalDescription(),
			required: required);
	}

	internal static ActionParameterOption Option(string value, LocalizedText label)
	{
		return new ActionParameterOption { Value = value, Label = label };
	}

	internal static GitHubActionException Invalid(LocalizedText message)
	{
		return new GitHubActionException(ActionResult.Failed(ActionErrorCodes.InvalidParameter, message));
	}

	internal static ActionResult Failed(GitHubException exception, bool writes)
	{
		ArgumentNullException.ThrowIfNull(exception);

		return exception.Kind switch
		{
			GitHubFailureKind.Unauthorized => ActionResult.Failed(ActionErrorCodes.ProviderRejected,
				GitHubText.Failure(exception.Kind)),
			GitHubFailureKind.MissingPermission => ActionResult.Failed(ActionErrorCodes.PermissionDenied,
				writes ? ActionErrors.WriteMissingPermission() : GitHubText.Failure(exception.Kind)),
			GitHubFailureKind.NotFound => ActionResult.Failed(ActionErrorCodes.NotFound,
				writes ? ActionErrors.WriteNotFound() : GitHubText.Failure(exception.Kind)),
			GitHubFailureKind.FeatureDisabled or GitHubFailureKind.FeatureUnavailable => ActionResult.Failed(
				ActionErrorCodes.Unavailable,
				GitHubText.Failure(exception.Kind)),
			GitHubFailureKind.RateLimited => ActionResult.Failed(ActionErrorCodes.Unavailable,
				ActionErrors.RateLimited()),
			GitHubFailureKind.Timeout => ActionResult.Failed(ActionErrorCodes.Timeout,
				GitHubText.Failure(exception.Kind)),
			GitHubFailureKind.Unreachable => ActionResult.Failed(ActionErrorCodes.NotConnected,
				GitHubText.Failure(exception.Kind)),
			_ => ActionResult.Failed(ActionErrorCodes.ProviderError, ActionErrors.Rejected())
		};
	}

	internal static GitHubAccountSnapshot? Account(IReadOnlyList<GitHubAccountSnapshot> accounts, string? entryId)
	{
		if (entryId is null)
		{
			return accounts.Count > 0 ? accounts[0] : null;
		}

		return accounts.FirstOrDefault(candidate => candidate.EntryId == entryId);
	}

	internal static bool SameRepository(GitHubDemand demand, string repository)
	{
		return string.Equals(demand.Params.Repository, repository, StringComparison.OrdinalIgnoreCase);
	}

	protected abstract Task<ActionResult> RunAsync(GitHubActionRun run);

	protected async Task<ActionResult> OpenAsync(Uri url, CancellationToken cancellationToken)
	{
		var result = await Target.Browser.OpenAsync(url, cancellationToken);
		return result == HostBrowserOpenResult.Opened
			? ActionResult.Success()
			: ActionResult.Failed(ActionErrorCodes.Unavailable, GitHubText.Browser(result));
	}

	private static DynamicOptionsResult Options(IEnumerable<(string Value, string Label)> options)
	{
		return new DynamicOptionsResult
		{
			Options = [.. options.Select(option => Option(option.Value, option.Label))],
			CacheSeconds = 0
		};
	}

	private async Task<IReadOnlyList<(string Value, string Label)>> WorkflowsAsync(
		GitHubAccountSnapshot account,
		string repository,
		CancellationToken cancellationToken)
	{
		var watched = account.Workflows
			.Where(workflow => string.Equals(workflow.Repository, repository, StringComparison.OrdinalIgnoreCase))
			.Select(workflow => (workflow.Workflow, workflow.Workflow))
			.ToList();
		if (Target.ClientFor(account.EntryId) is not { } client)
		{
			return watched;
		}

		try
		{
			var workflows = await client.GetWorkflowsAsync(repository, cancellationToken);
			return
			[
				.. workflows.Data
					.Select(workflow => (GitHubActionValues.Workflow(workflow.Path)
						?? workflow.Id.ToString(CultureInfo.InvariantCulture), workflow.Name))
			];
		}
		catch (GitHubException)
		{
			return watched;
		}
	}

	private sealed class Executor(GitHubAction action) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var accounts = action.Target.Accounts;
			var entryId = GitHubActionValues.Text(context.Parameters.GetValueOrDefault(AccountParameter));
			var account = Account(accounts, entryId);
			if (entryId is not null && account is null)
			{
				return ActionResult.Failed(ActionErrorCodes.NotFound, ActionErrors.AccountNotFound());
			}

			try
			{
				return await action.RunAsync(new GitHubActionRun(action.Target, account, context));
			}
			catch (GitHubActionException exception)
			{
				return exception.Result;
			}
			catch (GitHubException exception)
			{
				return Failed(exception, action.Writes);
			}
		}
	}
}
