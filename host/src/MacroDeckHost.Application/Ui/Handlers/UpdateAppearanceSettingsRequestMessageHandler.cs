using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Settings;
using MacroDeckHost.Application.Variables.Colors;
using Mediator;

namespace MacroDeckHost.Application.Ui.Handlers;

public class UpdateAppearanceSettingsRequestMessageHandler
	: IUiTransportMessageHandler<UpdateAppearanceSettingsRequest, UpdateAppearanceSettingsResponse>
{
	private readonly IAppPreferenceService _service;
	private readonly IMediator _mediator;
	private readonly IFontCatalog _fonts;
	private readonly IColorReferenceResolver _colors;
	private readonly IThemeCatalog _themes;

	public UpdateAppearanceSettingsRequestMessageHandler(
		IAppPreferenceService service,
		IMediator mediator,
		IFontCatalog fonts,
		IColorReferenceResolver colors,
		IThemeCatalog themes)
	{
		_colors = colors;
		_service = service;
		_mediator = mediator;
		_fonts = fonts;
		_themes = themes;
	}

	public async ValueTask<UpdateAppearanceSettingsResponse> Handle(
		UpdateAppearanceSettingsRequest request,
		CancellationToken cancellationToken)
	{
		var current = await _service.GetAppearance();
		var themeAccent = (current.Theme ?? BuiltInThemes.Default).AccentColor();
		var accent = current.AccentColorSource is { } stored
			? ColorSource.Incoming(request.AccentColorSource,
				request.AccentColor,
				stored,
				_colors,
				resolved => RgbaColor.Parse(resolved)?.ToOpaqueString() ?? themeAccent)
			?? stored
			: request.AccentColorSource ?? request.AccentColor;

		var settings = await _service.SetAppearance(request.ThemeMode,
			accent,
			NormalizeFontFamily(request.FontFamily));
		if (request.ThemeId is { } themeId && _themes.Contains(themeId))
		{
			settings = await _service.SetTheme(themeId);
		}

		await _mediator.Publish(new AppearanceChangedNotification(settings), cancellationToken);

		return AppearanceStateMessage.From<UpdateAppearanceSettingsResponse>(settings);
	}

	private string? NormalizeFontFamily(string? fontFamily)
	{
		var family = fontFamily?.Trim();
		if (string.IsNullOrEmpty(family))
		{
			return family;
		}

		return _fonts.FindAppFontFamily(family) ?? string.Empty;
	}
}
