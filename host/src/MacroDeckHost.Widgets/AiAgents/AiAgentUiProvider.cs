using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Sessions.InProcess;
using MacroDeckHost.Widgets.Configuration;
using MacroDeckHost.Widgets.Preview;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Widgets.AiAgents;

public sealed class AiAgentUiProvider : IBuiltInIntegrationUiProvider
{
	private readonly IAiAgentCoordinator _coordinator;
	private readonly AiAgentDialogs _dialogs;
	private readonly IAiAgentHub _hub;
	private readonly AiAgentIcons _icons;
	private readonly ILogger _logger;
	private readonly IAiAgentCommandPolicy _policy;
	private readonly IUiResourceStore _resources;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IWidgetSampleTextResolver _text;
	private readonly TimeProvider _time;
	private readonly TimeZoneInfo _timeZone;

	public AiAgentUiProvider(
		IAiAgentHub hub,
		IAiAgentCoordinator coordinator,
		IAiAgentCommandPolicy policy,
		AiAgentDialogs dialogs,
		IUiResourceStore resources,
		TimeProvider time,
		IServiceScopeFactory scopeFactory,
		IWidgetSampleTextResolver text,
		ILogger logger,
		TimeZoneInfo? timeZone = null,
		IIntegrationRegistry? integrations = null,
		IPluginIconUiResources? pluginIcons = null)
	{
		ArgumentNullException.ThrowIfNull(logger);

		_hub = hub;
		_coordinator = coordinator;
		_policy = policy;
		_dialogs = dialogs;
		_resources = resources;
		_time = time;
		_scopeFactory = scopeFactory;
		_text = text;
		_logger = logger.ForContext<AiAgentUiProvider>();
		_timeZone = timeZone ?? TimeZoneInfo.Local;
		_icons = new AiAgentIcons(resources, integrations, pluginIcons, _logger);
	}

	public string IntegrationId => AiAgentWidgetTypes.OwnerId;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new()
			{ Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new()
			{ Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
		new()
			{ Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive },
		new()
			{ Kind = UiSurfaceKinds.Dialog, SessionMode = UiSessionModes.Exclusive }
	];

	public async Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		var surface = request.Surface;

		return surface.Kind switch
		{
			UiSurfaceKinds.Config => CreateConfig(surface),
			UiSurfaceKinds.Dialog => await CreateDialogAsync(surface, cancellationToken).ConfigureAwait(false),
			UiSurfaceKinds.Widget or UiSurfaceKinds.Preview => await CreateWidgetAsync(surface).ConfigureAwait(false),
			_ => null
		};
	}

	private WidgetConfigSession? CreateConfig(UiSurface surface)
	{
		var data = WidgetConfigSurfaces.Data(surface);
		var snapshot = _hub.Snapshot;
		var view = WidgetConfigSurfaces.IsFor(surface, AiAgentWidgetTypes.Overview)
			? AiAgentWidgetConfigViews.Overview(data, snapshot)
			: WidgetConfigSurfaces.IsFor(surface, AiAgentWidgetTypes.Session)
				? AiAgentWidgetConfigViews.Session(data, snapshot)
				: WidgetConfigSurfaces.IsFor(surface, AiAgentWidgetTypes.Usage)
					? AiAgentWidgetConfigViews.Usage(data, snapshot)
					: WidgetConfigSurfaces.IsFor(surface, AiAgentWidgetTypes.UsageLimit)
						? AiAgentWidgetConfigViews.UsageLimit(data, snapshot)
						: null;

		return view is null ? null : new WidgetConfigSession(new UiView(surface, view));
	}

	private async Task<IUiSession?> CreateDialogAsync(UiSurface surface, CancellationToken cancellationToken)
	{
		if (AiAgentDialogs.Read(surface) is not { } target)
		{
			return null;
		}

		var viewId = ReadString(surface, UiDialogSurfaceAttributes.ViewId);
		var allowed = await _policy.AllowsCommandsAsync(target.WidgetId, cancellationToken).ConfigureAwait(false);
		var format = await FormatAsync().ConfigureAwait(false);
		var origin = new AiAgentEventOrigin();

		switch (viewId)
		{
			case AiAgentDialogs.RequestViewId:
			{
				var dialog = new AiAgentRequestDialog(target,
					allowed,
					_coordinator,
					session => _dialogs.OpenSession(origin.ClientId, target.WidgetId, session),
					_icons);
				return Live(surface, format, origin, dialog.Compute, dialog.Build);
			}
			case AiAgentDialogs.SessionViewId:
			{
				var dialog = new AiAgentSessionDialog(target,
					allowed,
					_coordinator,
					request => _dialogs.OpenRequest(origin.ClientId, target.WidgetId, request));
				return Live(surface, format, origin, dialog.Compute, dialog.Build);
			}
			default:
				return null;
		}
	}

	private async Task<IUiSession?> CreateWidgetAsync(UiSurface surface)
	{
		var widgetType = ReadString(surface, UiWidgetSurfaceAttributes.WidgetType);
		if (!AiAgentWidgetTypes.IsAiAgentWidget(widgetType))
		{
			return null;
		}

		var data = surface.Attributes.TryGetValue(UiWidgetSurfaceAttributes.Data, out var element)
			&& element.ValueKind == JsonValueKind.Object
				? element
				: default;
		var isSample = WidgetSamplePreview.IsRequested(surface);
		var context = new WidgetContext(surface,
			AiAgentWidgetIcons.EnsureRegistered(_resources),
			WidgetSafeArea.RadiusOf(surface),
			await FormatAsync().ConfigureAwait(false),
			isSample
				? await AiAgentWidgetSample.BuildAsync(_text, _time.GetUtcNow()).ConfigureAwait(false)
				: null,
			!isSample && surface.Kind == UiSurfaceKinds.Widget ? WidgetConfigSurfaces.WidgetId(surface) : null,
			new AiAgentEventOrigin());

		return widgetType switch
		{
			AiAgentWidgetTypes.Overview => Overview(context, data),
			AiAgentWidgetTypes.Session => Session(context, data),
			AiAgentWidgetTypes.Usage => Usage(context, data),
			_ => UsageLimit(context, data)
		};
	}

	private IUiSession Overview(WidgetContext context, JsonElement data)
	{
		var settings = AiAgentOverviewSettings.Parse(data);
		if (context.Sample is not null)
		{
			settings = settings with { Providers = [], Agents = [] };
		}

		return Create(context,
			(snapshot, now, format) => AiAgentWidgetStates.Overview(snapshot, now, settings, format, _icons),
			(state, _) => AiAgentOverviewView.Build(state,
				settings,
				context.Icon,
				context.Radius,
				context.WidgetId is { } widgetId ? row => Open(context, widgetId, row) : null));
	}

	private IUiSession Session(WidgetContext context, JsonElement data)
	{
		var settings = AiAgentSessionSettings.Parse(data);
		if (context.Sample is not null)
		{
			settings = settings with
			{
				IsChosen = false,
				Providers = [],
				Agents = [],
				Kinds = [],
				Statuses = [],
				Project = string.Empty
			};
		}

		string? shown = null;

		return Create(context,
			(snapshot, now, format) => AiAgentWidgetStates.Session(snapshot, now, settings, format, shown, _icons),
			(state, change) => AiAgentSessionView.Build(state,
				settings,
				context.Icon,
				context.Radius,
				context.WidgetId is { } widgetId ? () => Open(context, widgetId, state.Value.Row) : null,
				context.WidgetId is null
					? null
					: () => change(() =>
					{
						var sessions = AiAgentWidgetStates.Sessions(_hub.Snapshot, settings);
						shown = sessions.Count == 0
							? null
							: sessions[(state.Value.Index + 1) % sessions.Count].Ref;
					})));
	}

	private IUiSession Usage(WidgetContext context, JsonElement data)
	{
		var settings = AiAgentUsageSettings.Parse(data);
		if (context.Sample is not null)
		{
			settings = settings with { Accounts = [] };
		}

		return Create(context,
			(snapshot, now, format) => AiAgentWidgetStates.Usage(snapshot, now, settings, format),
			(state, _) => AiAgentUsageView.Build(state, settings, context.Icon, context.Radius));
	}

	private IUiSession UsageLimit(WidgetContext context, JsonElement data)
	{
		var settings = AiAgentUsageLimitSettings.Parse(data);
		if (context.Sample is not null)
		{
			settings = settings with { Limit = string.Empty };
		}

		return Create(context,
			(snapshot, now, format) => AiAgentWidgetStates.UsageLimit(snapshot, now, settings, format),
			(state, _) => AiAgentUsageLimitView.Build(state, settings, context.Icon, context.Radius));
	}

	private void Open(WidgetContext context, Guid widgetId, AiAgentRow? row)
	{
		if (row?.RequestRef is { } request)
		{
			_dialogs.OpenRequest(context.Origin.ClientId, widgetId, request);
		}
		else if (row?.SessionRef is { } session)
		{
			_dialogs.OpenSession(context.Origin.ClientId, widgetId, session);
		}
	}

	private IUiSession Create<TState>(
		WidgetContext context,
		Func<AiAgentSnapshot, DateTimeOffset, AiAgentFormat, TState> compute,
		Func<UiState<TState>, Action<Action>, UiElement> build)
	{
		return context.Sample is { } sample
			? new StaticWidgetUiSession(new UiView(context.Surface,
				build(new UiState<TState>(compute(sample, _time.GetUtcNow(), context.Format)),
					_ =>
					{
					})))
			: Live(context.Surface, context.Format, context.Origin, compute, build);
	}

	private AiAgentUiSession<TState> Live<TState>(
		UiSurface surface,
		AiAgentFormat format,
		AiAgentEventOrigin origin,
		Func<AiAgentSnapshot, DateTimeOffset, AiAgentFormat, TState> compute,
		Func<UiState<TState>, Action<Action>, UiElement> build)
	{
		return new AiAgentUiSession<TState>(surface,
			_hub,
			_time,
			format,
			TryFormatAsync,
			origin,
			compute,
			build,
			_icons);
	}

	private async Task<AiAgentFormat> FormatAsync()
	{
		return new AiAgentFormat(await TimeFormatResolver.ResolveAsync(_scopeFactory).ConfigureAwait(false), _timeZone);
	}

	private async Task<AiAgentFormat?> TryFormatAsync()
	{
		try
		{
			return await FormatAsync().ConfigureAwait(false);
		}
#pragma warning disable CA1031 // A timer refresh has nobody to report to; the widget keeps its last format.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			_logger.Warning(exception, "Reading the time format for an AI agent widget failed");
			return null;
		}
	}

	private static string? ReadString(UiSurface surface, string name)
	{
		return surface.Attributes.TryGetValue(name, out var element) && element.ValueKind == JsonValueKind.String
			? element.GetString()
			: null;
	}

	private sealed record WidgetContext(
		UiSurface Surface,
		UiResource Icon,
		int Radius,
		AiAgentFormat Format,
		AiAgentSnapshot? Sample,
		Guid? WidgetId,
		AiAgentEventOrigin Origin);
}
