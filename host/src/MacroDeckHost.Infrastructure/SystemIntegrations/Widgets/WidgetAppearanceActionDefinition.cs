using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Localization;
using Serilog;

namespace MacroDeckHost.Infrastructure.SystemIntegrations.Widgets;

internal sealed class WidgetAppearanceActionDefinition : IDynamicOptionsActionDefinition
{
	private static readonly ILogger _logger =
		IntegrationLog.For<WidgetAppearanceActionDefinition>(WidgetIntegration.IntegrationId);

	private readonly Func<ActionExecutionContext, WidgetAppearanceProperty> _property;
	private readonly Func<IWidgetApi?> _widgets;
	private readonly Func<ActionExecutionContext, WidgetAppearancePatch> _buildPatch;
	private readonly Func<ActionExecutionContext, IReadOnlyCollection<WidgetAppearanceProperty>>? _buildClears;
	private readonly Func<ActionExecutionContext, IWidgetApi, string, ActionResult?>? _onApplyFailed;

	public WidgetAppearanceActionDefinition(
		string id,
		LocalizedText name,
		LocalizedText description,
		WidgetAppearanceProperty property,
		IReadOnlyList<ActionParameter> parameters,
		Func<IWidgetApi?> widgets,
		Func<ActionExecutionContext, WidgetAppearancePatch> buildPatch,
		Func<ActionExecutionContext, IReadOnlyCollection<WidgetAppearanceProperty>>? buildClears = null,
		Func<ActionExecutionContext, IWidgetApi, string, ActionResult?>? onApplyFailed = null,
		Func<ActionExecutionContext, WidgetAppearanceProperty>? propertyOf = null)
	{
		Id = id;
		Name = name;
		Description = description;
		_property = propertyOf ?? (_ => property);
		_widgets = widgets;
		_buildPatch = buildPatch;
		_buildClears = buildClears;
		_onApplyFailed = onApplyFailed;

		Parameters =
		[
			WidgetActionParameters.TargetParameter(),
			WidgetActionParameters.StateParameter(),
			.. parameters
		];
	}

	public string Id { get; }
	public LocalizedText Name { get; }
	public LocalizedText Description { get; }
	public IReadOnlyList<ActionParameter> Parameters { get; }

	public IActionExecutor CreateExecutor()
	{
		return new Executor(_property, _widgets, _buildPatch, _buildClears, _onApplyFailed);
	}

	public Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(WidgetActionParameters.ResolveStateOptions(_widgets(), context));
	}

	private sealed class Executor : IActionExecutor
	{
		private readonly Func<ActionExecutionContext, WidgetAppearanceProperty> _property;
		private readonly Func<IWidgetApi?> _widgets;
		private readonly Func<ActionExecutionContext, WidgetAppearancePatch> _buildPatch;
		private readonly Func<ActionExecutionContext, IReadOnlyCollection<WidgetAppearanceProperty>>? _buildClears;
		private readonly Func<ActionExecutionContext, IWidgetApi, string, ActionResult?>? _onApplyFailed;

		public Executor(
			Func<ActionExecutionContext, WidgetAppearanceProperty> property,
			Func<IWidgetApi?> widgets,
			Func<ActionExecutionContext, WidgetAppearancePatch> buildPatch,
			Func<ActionExecutionContext, IReadOnlyCollection<WidgetAppearanceProperty>>? buildClears,
			Func<ActionExecutionContext, IWidgetApi, string, ActionResult?>? onApplyFailed)
		{
			_property = property;
			_widgets = widgets;
			_buildPatch = buildPatch;
			_buildClears = buildClears;
			_onApplyFailed = onApplyFailed;
		}

		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var widgets = _widgets();
			var widgetId = WidgetActionParameters.TargetOf(context);

			if (string.IsNullOrEmpty(widgetId))
			{
				_logger.Warning("Widget action skipped: 'This widget' resolved to nothing");
				return ActionResult.Failed(ActionErrorCodes.NotFound,
					AppStrings.Integrations.Widgets.Errors.NoOwnerWidget());
			}

			if (widgets is null)
			{
				_logger.Warning("Widget action skipped: the widget API is unavailable");
				return ActionResult.Failed(ActionErrorCodes.Unavailable,
					AppStrings.Integrations.Widgets.Errors.WidgetsUnavailable());
			}

			var request = new WidgetAppearanceRequest
			{
				WidgetId = widgetId,
				Patch = _buildPatch(context),
				ClearProperties = _buildClears?.Invoke(context) ?? [],
				StateIds = WidgetActionParameters.ResolveStateIds(context)
			};

			var outcome = widgets is IWidgetAppearanceOutcomeApi outcomes
				? await outcomes.ApplyWithOutcomeAsync(request, context.CancellationToken)
				: await widgets.ApplyAsync(request, context.CancellationToken)
					? WidgetAppearanceOutcome.Changed
					: WidgetAppearanceOutcome.Unchanged;

			if (outcome == WidgetAppearanceOutcome.Changed)
			{
				return ActionResult.Success();
			}

			if (_onApplyFailed?.Invoke(context, widgets, widgetId) is { } classified)
			{
				return classified;
			}

			if (outcome == WidgetAppearanceOutcome.Rejected)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter,
					AppStrings.Integrations.Widgets.Errors.ValueRejected());
			}

			if (outcome == WidgetAppearanceOutcome.WriteFailed)
			{
				return ActionResult.Failed(ActionErrorCodes.ProviderError,
					AppStrings.Integrations.Widgets.Errors.WriteFailed());
			}

			var target = widgets.GetWidgets().FirstOrDefault(w => w.Id == widgetId);
			if (target is null)
			{
				return ActionResult.Failed(ActionErrorCodes.NotFound,
					AppStrings.Integrations.Widgets.Errors.WidgetNotFound(widgetId));
			}

			// Unchanged on a supported property is a repeat run with nothing to change, not a failure.
			return target.AppearanceProperties.Contains(_property(context))
				? ActionResult.Success()
				: ActionResult.Failed(ActionErrorCodes.InvalidParameter,
					AppStrings.ActionBuilder.WidgetAppearance.Unsupported());
		}
	}
}
