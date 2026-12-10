using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Application.Profiles;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Sessions.InProcess;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Widgets.Configuration;
using MacroDeckHost.Widgets.Preview;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Widgets.Slider;

public sealed class SliderWidgetUiProvider : IBuiltInWidgetUiProvider
{
	private readonly IWidgetIconResources _iconResources;
	private readonly IHostLockState _lockState;
	private readonly IWidgetSampleTextResolver _sampleText;
	private readonly TimeProvider _timeProvider;
	private readonly VariableRegistry _variables;
	private readonly IVariableChangeNotifier _variableNotifier;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IWidgetTriggerService _triggerService;
	private readonly IFolderCache _folderCache;
	private readonly IUiTransport _uiTransport;
	private readonly IWidgetRenderSignals _renderSignals;
	private readonly IIconPackCache _iconPackCache;
	private readonly IFontCatalog _fonts;
	private readonly VirtualWidgetPress? _virtualPress;
	private readonly ILocalizationResolver? _localization;

	public SliderWidgetUiProvider(
		IWidgetIconResources iconResources,
		IHostLockState lockState,
		IWidgetSampleTextResolver sampleText,
		TimeProvider timeProvider,
		VariableRegistry variables,
		IVariableChangeNotifier variableNotifier,
		IServiceScopeFactory scopeFactory,
		IWidgetTriggerService triggerService,
		IFolderCache folderCache,
		IUiTransport uiTransport,
		IWidgetRenderSignals renderSignals,
		IIconPackCache iconPackCache,
		IFontCatalog fonts,
		VirtualWidgetPress? virtualPress = null,
		ILocalizationResolver? localization = null)
	{
		_virtualPress = virtualPress;
		_localization = localization;
		_renderSignals = renderSignals;
		_iconPackCache = iconPackCache;
		_fonts = fonts;
		_triggerService = triggerService;
		_folderCache = folderCache;
		_uiTransport = uiTransport;
		_iconResources = iconResources;
		_lockState = lockState;
		_sampleText = sampleText;
		_timeProvider = timeProvider;
		_variables = variables;
		_variableNotifier = variableNotifier;
		_scopeFactory = scopeFactory;
	}

	public string WidgetTypeId => WidgetTypeIds.Slider;

	public bool HasSetup => true;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new()
			{ Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
		new()
			{ Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
		new()
			{ Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive }
	];

	public async Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		if (UiWidgetSurface.IsSetupFor(request.Surface, WidgetTypeId))
		{
			var setupView = new UiView(request.Surface,
				SliderWidgetSetupView.Build(WidgetConfigSurfaces.Data(request.Surface),
					new SliderTitleSuggestion(_variables, null, await ResolverAsync().ConfigureAwait(false))));

			return new WidgetConfigSession(setupView);
		}

		if (request.Surface.Kind == UiSurfaceKinds.Config)
		{
			if (!WidgetConfigSurfaces.IsFor(request.Surface, WidgetTypeId))
			{
				return null;
			}

			var configData = WidgetConfigSurfaces.Data(request.Surface);
			var configWidgetId = WidgetConfigSurfaces.WidgetId(request.Surface);
			var configured = SliderWidgetData.Parse(configData);

			if (configured.ValueVariable is null && configWidgetId is { } configOwner)
			{
				await SliderDefaultVariable.EnsureAsync(configOwner, configured.Min, _variables, _scopeFactory)
					.ConfigureAwait(false);
			}

			var configView = new UiView(request.Surface,
				SliderWidgetConfigView.Build(configData,
					_variables,
					_iconPackCache,
					_fonts,
					configWidgetId,
					await ResolverAsync().ConfigureAwait(false)));

			return new WidgetConfigSession(configView);
		}

		if (request.Surface.Kind is not (UiSurfaceKinds.Widget or UiSurfaceKinds.Preview))
		{
			return null;
		}

		var config = SliderWidgetData.Parse(DataElement(request.Surface));

		if (WidgetSamplePreview.IsRequested(request.Surface))
		{
			config = await SliderWidgetSample.BuildAsync(config, _sampleText).ConfigureAwait(false);
		}

		var icon = await _iconResources.ResolveAsync(config.Icon, cancellationToken).ConfigureAwait(false);

		// Neither surface reads before the tree exists: opening the session is what a tile waits on to draw
		// anything at all, so both start empty, read once the session is up, and patch the value in.
		var state = new UiState<SliderWidgetReadout>(SliderWidgetReadout.Empty);
		var isWidgetSurface = request.Surface.Kind == UiSurfaceKinds.Widget;

		var scopeWidgetId = SurfaceGuid(request.Surface,
			isWidgetSurface ? UiWidgetSurfaceAttributes.WidgetId : UiWidgetSurfaceAttributes.VariableScopeWidgetId);

		if (isWidgetSurface && config.ValueVariable is null && scopeWidgetId is { } owner)
		{
			await SliderDefaultVariable.EnsureAsync(owner, config.Min, _variables, _scopeFactory).ConfigureAwait(false);
		}

		var variable = config.ValueVariable is not null || scopeWidgetId is not null
			? new SliderVariableBinding(config.ValueVariable ?? SliderDefaultVariable.Name,
				config.Min,
				config.Max,
				config.Step,
				_variables,
				_variableNotifier,
				_scopeFactory,
				scopeWidgetId,
				config.ValueVariable is null,
				config.CustomStep)
			: null;

		var doublePress = isWidgetSurface && config.HasDoublePressFlow && scopeWidgetId is { } widgetId
			? new SliderDoublePressBinding(widgetId, _folderCache, _triggerService, _uiTransport)
			: null;

		var label = config.ShowLabel
			? WidgetCaptionTemplate.Create(config.Label, _variables, _variableNotifier, scopeWidgetId?.ToString())
			: null;

		var stateRenderer = new VariableTemplateRenderer(_variables, _timeProvider);
		var stateBinding = config.StateColors is { } stateColors
			? new SliderStateBinding(stateColors,
				new UiState<SliderStateColor?>(null),
				stateRenderer,
				new ActionConditionEvaluator(stateRenderer),
				_variableNotifier,
				scopeWidgetId)
			: null;

		try
		{
			var virtualWidgetId = _virtualPress?.VirtualWidgetIdOf(request.Surface);
			var session = new SliderWidgetSession(state,
				_lockState,
				_timeProvider,
				isWidgetSurface,
				variable,
				doublePress,
				label,
				virtualWidgetId is null
					? null
					: (originClientId, ct) => _virtualPress!.RouteAsync(virtualWidgetId,
						WidgetTriggerTypes.DoublePress,
						originClientId,
						ct),
				stateBinding);

			var accent = new UiState<string?>(config.Color);
			var element = SliderWidgetView.Build(
				variable is null ? config : config with { ValueVariable = variable.Name },
				state,
				icon,
				session.BuildEvents(),
				WidgetSafeArea.RadiusOf(request.Surface),
				label,
				accent,
				stateBinding?.State);
			var view = new UiView(request.Surface, element);

			session.Attach(view);

			if (isWidgetSurface && scopeWidgetId is { } followed)
			{
				session.FollowAccentColor(_renderSignals, followed.ToString(), config, accent);
			}

			return session;
		}
		catch
		{
			label?.Dispose();

			throw;
		}
	}

	private async Task<Func<LocalizedText, string?>?> ResolverAsync()
	{
		if (_localization is not { } localization)
		{
			return null;
		}

		var culture = await ActiveLocalization.Culture(_scopeFactory).ConfigureAwait(false);
		return text => localization.Resolve(text, culture);
	}

	private static Guid? SurfaceGuid(UiSurface surface, string attribute)
	{
		return surface.Attributes.TryGetValue(attribute, out var id)
			&& id.ValueKind == JsonValueKind.String
			&& Guid.TryParse(id.GetString(), out var widgetId)
				? widgetId
				: null;
	}

	private static JsonElement DataElement(UiSurface surface)
	{
		return surface.Attributes.TryGetValue(UiWidgetSurfaceAttributes.Data, out var data) ? data : default;
	}
}
