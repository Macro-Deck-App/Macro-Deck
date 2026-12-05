using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal abstract class FileSystemActionDefinition : IActionDefinition
{
	protected FileSystemActionDefinition(FileSystemActionServices services)
	{
		Services = services;
	}

	public abstract string Id { get; }

	public abstract LocalizedText Name { get; }

	public abstract LocalizedText Description { get; }

	public abstract IReadOnlyList<ActionParameter> Parameters { get; }

	public ActionRiskCategory RiskCategory => ActionRiskCategory.Files;

	protected FileSystemActionServices Services { get; }

	public IActionExecutor CreateExecutor()
	{
		return new Executor(this);
	}

	protected abstract Task<ActionResult> RunAsync(ActionExecutionContext context);

	protected static string? Read(ActionExecutionContext context, string name)
	{
		return FileSystemActionValues.ReadString(context.Parameters, name);
	}

	protected static bool ReadBool(ActionExecutionContext context, string name, bool fallback)
	{
		return FileSystemActionValues.ReadBool(context.Parameters, name, fallback);
	}

	protected static string ReadChoice(
		ActionExecutionContext context,
		string name,
		string fallback,
		params string[] allowed)
	{
		return FileSystemActionValues.ReadChoice(context.Parameters, name, fallback, allowed);
	}

	protected static string RequireVariable(ActionExecutionContext context, string name)
	{
		var variable = Read(context, name)?.Trim();
		if (string.IsNullOrEmpty(variable))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.NoVariable());
		}

		return variable;
	}

	protected async Task<ActionResult> WriteVariableAsync(
		ActionExecutionContext context,
		string name,
		VariableType type,
		object value)
	{
		var integration = Services.Context();
		var written = integration is not null
			&& await ActionVariableTarget.WriteAsync(integration.UserVariables,
					integration.Variables,
					name,
					UserVariableContext.From(context),
					type,
					value,
					Services.Logger,
					context.CancellationToken)
				.ConfigureAwait(false);
		return written
			? ActionResult.Success()
			: ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.VariableNotWritten(name));
	}

	private async Task<ActionResult> RunGuardedAsync(ActionExecutionContext context)
	{
		ActionResult result;
		try
		{
			result = await RunAsync(context).ConfigureAwait(false);
		}
		catch (FileSystemActionException exception)
		{
			result = exception.Result;
		}
		catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
		{
			await RecordAsync(context, ActionOutcomes.Cancelled, default).ConfigureAwait(false);
			throw;
		}
		catch (Exception exception)
		{
			result = FileSystemErrors.From(exception, PrimaryPath(context), Services.Logger);
		}

		await RecordAsync(context,
				result.Status == ActionResultStatus.Failed ? ActionOutcomes.Failed : ActionOutcomes.Succeeded,
				result.Status == ActionResultStatus.Failed ? result.ErrorMessage : default)
			.ConfigureAwait(false);
		return result;
	}

	private static string? PrimaryPath(ActionExecutionContext context)
	{
		return Read(context, FileSystemParameters.PathName) ?? Read(context, FileSystemParameters.SourceName);
	}

	// The snapshot is taken before the action returns, so a flow step right after it already reads it.
	private async Task RecordAsync(ActionExecutionContext context, string outcome, LocalizedText error)
	{
		var raw = PrimaryPath(context)?.Trim() ?? string.Empty;
		string path;
		try
		{
			path = raw.Length == 0 ? raw : FileSystemPaths.ResolveFile(raw);
		}
		catch (FileSystemActionException)
		{
			path = raw;
		}

		Services.Activity.RecordAction(Id, path, outcome, error);
		try
		{
			await Services.ActionRecorded().ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			Services.Logger.Debug(exception, "The last file system action could not be published");
		}
	}

	private sealed class Executor : IActionExecutor
	{
		private readonly FileSystemActionDefinition _definition;

		public Executor(FileSystemActionDefinition definition)
		{
			_definition = definition;
		}

		public Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			return _definition.RunGuardedAsync(context);
		}
	}
}
