using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Ui.Modals;
using MacroDeckHost.Widgets.Configuration;
using ILogger = Serilog.ILogger;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed record AiAgentDialogTarget(Guid WidgetId, string Ref);

public sealed class AiAgentDialogs
{
	public const string RequestViewId = "ai-agent-request";

	public const string SessionViewId = "ai-agent-session";

	private const string RefKey = "ref";

	private const string WidgetIdKey = "widgetId";

	private readonly IUiInteractionsFactory _interactions;
	private readonly ILogger _logger;

	public AiAgentDialogs(IUiInteractionsFactory interactions, ILogger logger)
	{
		ArgumentNullException.ThrowIfNull(logger);

		_interactions = interactions;
		_logger = logger.ForContext<AiAgentDialogs>();
	}

	internal void OpenRequest(string? clientId, Guid widgetId, string requestRef)
	{
		Open(clientId, RequestViewId, Strings.Dialog.RequestTitle(), widgetId, requestRef);
	}

	internal void OpenSession(string? clientId, Guid widgetId, string sessionRef)
	{
		Open(clientId, SessionViewId, Strings.Dialog.SessionTitle(), widgetId, sessionRef);
	}

	internal static AiAgentDialogTarget? Read(UiSurface surface)
	{
		var data = surface.Attributes.TryGetValue(UiDialogSurfaceAttributes.Data, out var element) ? element : default;

		return Guid.TryParse(WidgetConfigJson.ReadString(data, WidgetIdKey), out var widgetId)
			&& WidgetConfigJson.ReadString(data, RefKey) is { Length: > 0 } target
				? new AiAgentDialogTarget(widgetId, target)
				: null;
	}

	private void Open(string? clientId, string viewId, LocalizedText title, Guid widgetId, string target)
	{
		if (string.IsNullOrEmpty(clientId))
		{
			return;
		}

		_ = OpenAsync(clientId,
			new ModalDefinition
			{
				ViewId = viewId,
				Title = title,
				Data = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
				{
					[WidgetIdKey] = JsonSerializer.SerializeToElement(widgetId.ToString()),
					[RefKey] = JsonSerializer.SerializeToElement(target)
				}
			});
	}

	private async Task OpenAsync(string clientId, ModalDefinition modal)
	{
		try
		{
			if (!await _interactions.ForIntegration(AiAgentWidgetTypes.OwnerId)
				.ShowModalAsync(clientId, modal)
				.ConfigureAwait(false))
			{
				_logger.Warning("The {ViewId} dialog could not be opened on client {ClientId}", modal.ViewId, clientId);
			}
		}
#pragma warning disable CA1031 // A press has nobody to report to; the fault is logged instead of lost.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			_logger.Warning(exception, "Opening the {ViewId} dialog failed", modal.ViewId);
		}
	}
}
