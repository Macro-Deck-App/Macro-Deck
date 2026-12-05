using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Params;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal interface IJiraActionTarget
{
	IReadOnlyList<JiraSnapshot> Snapshots { get; }

	IHostBrowser Browser { get; }

	IUserVariableApi? UserVariables { get; }

	IVariableApi? Variables { get; }

	IJiraClient? ClientFor(string entryId);

	void Refresh(string entryId);
}

internal sealed record JiraActionSession(JiraSnapshot Snapshot, IJiraClient Client);

internal abstract class JiraAction : IDynamicOptionsActionDefinition
{
	public const string InstanceParameter = "instance";

	protected JiraAction(
		string id,
		LocalizedText name,
		LocalizedText description,
		IJiraActionTarget target,
		IReadOnlyList<ActionParameter> parameters)
	{
		Id = id;
		Name = name;
		Description = description;
		Target = target;
		Parameters =
		[
			ActionParameter.DynamicChoice(InstanceParameter, Params.Instance(), required: true),
			.. parameters
		];
	}

	public string Id { get; }

	public LocalizedText Name { get; }

	public LocalizedText Description { get; }

	public IReadOnlyList<ActionParameter> Parameters { get; }

	protected IJiraActionTarget Target { get; }

	public IActionExecutor CreateExecutor()
	{
		return new Executor(this);
	}

	public async Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (context.ParameterName == InstanceParameter)
		{
			return new DynamicOptionsResult
			{
				Options =
				[
					.. Target.Snapshots.Select(snapshot => new ActionParameterOption
					{
						Value = snapshot.EntryId,
						Label = snapshot.Title
					})
				],
				CacheSeconds = 0
			};
		}

		var session = Session(Text(context.CurrentParameters.GetValueOrDefault(InstanceParameter)));
		if (session is null)
		{
			return new DynamicOptionsResult { Options = [], CacheSeconds = 0 };
		}

		try
		{
			var options = await OptionsAsync(context, session, cancellationToken);
			return new DynamicOptionsResult { Options = options, CacheSeconds = 0 };
		}
		catch (JiraException)
		{
			return new DynamicOptionsResult { Options = [], CacheSeconds = 0 };
		}
	}

	protected virtual Task<IReadOnlyList<ActionParameterOption>> OptionsAsync(
		DynamicOptionsContext context,
		JiraActionSession session,
		CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ActionParameterOption>>([]);
	}

	protected abstract Task<ActionResult> RunAsync(JiraActionSession session, ActionExecutionContext context);

	protected JiraActionSession? Session(string? entryId)
	{
		if (string.IsNullOrEmpty(entryId))
		{
			return null;
		}

		var snapshot = Target.Snapshots.FirstOrDefault(candidate => candidate.EntryId == entryId);
		return snapshot is not null && Target.ClientFor(entryId) is { } client
			? new JiraActionSession(snapshot, client)
			: null;
	}

	public static ActionResult Failed(JiraException exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		var message = JiraText.Failure(exception.Failure, exception.Detail);
		var code = exception.Failure switch
		{
			JiraFailure.Unauthorized or JiraFailure.Rejected => ActionErrorCodes.ProviderRejected,
			JiraFailure.Forbidden => ActionErrorCodes.PermissionDenied,
			JiraFailure.NotFound => ActionErrorCodes.NotFound,
			JiraFailure.Timeout => ActionErrorCodes.Timeout,
			JiraFailure.Unreachable => ActionErrorCodes.NotConnected,
			JiraFailure.Incompatible => ActionErrorCodes.Unavailable,
			_ => ActionErrorCodes.ProviderError
		};
		return ActionResult.Failed(code, message);
	}

	internal static string? Text(object? value)
	{
		var text = JiraWatchSettings.Text(value);
		return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
	}

	internal static bool Flag(object? value)
	{
		return value switch
		{
			bool flag => flag,
			string text => bool.TryParse(text, out var parsed) && parsed,
			JsonElement { ValueKind: JsonValueKind.True } => true,
			_ => false
		};
	}

	internal static ActionResult InvalidIssueKey()
	{
		return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.InvalidIssueKey());
	}

	private sealed class Executor(JiraAction action) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			if (Text(context.Parameters.GetValueOrDefault(InstanceParameter)) is not { } entryId)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectInstance());
			}

			if (action.Session(entryId) is not { } session)
			{
				return ActionResult.Failed(ActionErrorCodes.NotFound, Errors.InstanceNotFound());
			}

			try
			{
				return await action.RunAsync(session, context);
			}
			catch (JiraException exception)
			{
				action.Target.Refresh(entryId);
				return Failed(exception);
			}
		}
	}
}
