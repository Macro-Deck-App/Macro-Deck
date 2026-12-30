using System.Text.Json;
using MacroDeck.Localization;
using MacroDeckHost.Api.Support;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.Themes;
using MacroDeckHost.Auth;
using MacroDeckHost.Localization;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/themes")]
public class ThemesController : ControllerBase
{
	private const long MaxRequestBytes = 1024 * 1024;
	private const long MaxImportBytes = ThemePackageLimits.MaxArchiveBytes + MaxRequestBytes;
	private const long MaxAssetRequestBytes = ThemePackageLimits.MaxAssetBytes + MaxRequestBytes;
	private const int Mebibyte = 1024 * 1024;

	private readonly IThemeCatalog _themes;
	private readonly IAppPreferenceService _preferences;
	private readonly IFontCatalog _fonts;
	private readonly IThemeAssetStore _assets;
	private readonly IThemeImageProcessor _images;
	private readonly IUiTransport _ui;
	private readonly IMediator _mediator;
	private readonly ILogger _logger;

	public ThemesController(
		IThemeCatalog themes,
		IAppPreferenceService preferences,
		IFontCatalog fonts,
		IThemeAssetStore assets,
		IThemeImageProcessor images,
		IUiTransport ui,
		IMediator mediator,
		ILogger logger)
	{
		_themes = themes;
		_preferences = preferences;
		_fonts = fonts;
		_assets = assets;
		_images = images;
		_ui = ui;
		_mediator = mediator;
		_logger = logger.ForContext<ThemesController>();
	}

	[HttpGet]
	public GetThemesResponse GetAll()
	{
		return new GetThemesResponse
		{
			Themes = _themes.List()
				.Select(entry => ThemeModel.From(entry.Theme, entry.BuiltIn, entry.Preview))
				.ToList()
		};
	}

	[HttpGet("/api/theme-tokens")]
	public GetThemeTokensResponse GetTokens()
	{
		return new GetThemeTokensResponse();
	}

	[HttpGet("{themeId}")]
	public ActionResult<GetThemeResponse> Get(string themeId)
	{
		if (_themes.Source(themeId) is not { } source)
		{
			return NotFound();
		}

		var theme = BuiltInThemes.Resolve(source.Document);
		return new GetThemeResponse
		{
			BuiltIn = source.BuiltIn,
			Document = JsonSerializer.Deserialize<JsonElement>(ThemeDocumentWriter.Write(source.Document)),
			IgnoredValues = source.IgnoredPaths.ToList(),
			Theme = theme,
			FontFamily = ThemeFonts.Installed(_fonts, theme)
		};
	}

	[HttpPost("preview")]
	[RequestSizeLimit(MaxRequestBytes)]
	public PreviewThemeResponse Preview([FromBody] JsonElement document)
	{
		var read = _themes.Read(JsonSerializer.SerializeToUtf8Bytes(document));
		if (read.Document is not { } readable)
		{
			return new PreviewThemeResponse
			{
				Error = new TransportError { Code = $"{read.Rejection}", Message = Describe(read.Rejection) }
			};
		}

		var theme = BuiltInThemes.Resolve(readable);
		return new PreviewThemeResponse
		{
			Success = true,
			Theme = theme,
			FontFamily = ThemeFonts.Installed(_fonts, theme),
			IgnoredValues = read.IgnoredPaths.ToList()
		};
	}

	[HttpPut("{themeId}")]
	[RequestSizeLimit(MaxRequestBytes)]
	public async Task<ImportThemeResponse> Save(
		string themeId,
		[FromBody] JsonElement document,
		CancellationToken ct)
	{
		try
		{
			return await Stored(_themes.Save(themeId, JsonSerializer.SerializeToUtf8Bytes(document)), ct);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Theme {ThemeId} could not be saved", LogText.Neutralize(themeId));
			return ImportFailure("NotSaved", AppStrings.Errors.Themes.NotSaved());
		}
	}

	[HttpPost("import")]
	[DisableFormValueModelBinding]
	[RequestSizeLimit(MaxImportBytes)]
	[RequestFormLimits(MultipartBodyLengthLimit = MaxImportBytes)]
	public async Task<ImportThemeResponse> Import(CancellationToken ct)
	{
		try
		{
			return await ReadFirstFile(ct) is { } file
				? await Stored(_themes.Import(file.Content), ct)
				: ImportFailure("ValidationError", AppStrings.Errors.Common.MultipartBodyRequired());
		}
		catch (BadHttpRequestException exception)
			when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return ImportFailure($"{ThemeRejection.PackageTooLarge}", Describe(ThemeRejection.PackageTooLarge));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A theme could not be saved");
			return ImportFailure("NotSaved", AppStrings.Errors.Themes.NotSaved());
		}
	}

	[HttpPost("import-from-path")]
	public async Task<ImportThemeResponse> ImportFromPath(ImportThemeFromPathRequest body, CancellationToken ct)
	{
		if (PortabilityHttp.RefuseUnlessDesktop(HttpContext) is { } refusal)
		{
			return new ImportThemeResponse { Error = refusal };
		}

		var file = await ArchivePathReader.Read(body.Path,
			[ThemePackage.FileExtension, ".json"],
			ThemePackageLimits.MaxArchiveBytes,
			ct);
		if (!file.Success)
		{
			return new ImportThemeResponse { Error = PortabilityHttp.ToTransportError(file) };
		}

		try
		{
			return await Stored(_themes.Import(file.Data!), ct);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A theme could not be saved");
			return ImportFailure("NotSaved", AppStrings.Errors.Themes.NotSaved());
		}
	}

	[HttpGet("{themeId}/export")]
	public IActionResult Export(string themeId)
	{
		try
		{
			return _themes.Export(themeId) is { } export
				? File(export.Content, "application/zip", export.FileName)
				: NotFound();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Theme {ThemeId} could not be exported", LogText.Neutralize(themeId));
			return StatusCode(StatusCodes.Status500InternalServerError);
		}
	}

	[HttpPost("/api/theme-assets")]
	[DisableFormValueModelBinding]
	[RequestSizeLimit(MaxAssetRequestBytes)]
	[RequestFormLimits(MultipartBodyLengthLimit = MaxAssetRequestBytes)]
	public async Task<UploadThemeAssetResponse> UploadAsset([FromQuery] ThemeAssetKind kind, CancellationToken ct)
	{
		try
		{
			if (await ReadFirstFile(ct) is not { } file)
			{
				return AssetFailure("ValidationError", AppStrings.Errors.Common.MultipartBodyRequired());
			}

			if (file.Content.Length > ThemePackageLimits.MaxAssetBytes)
			{
				return AssetTooLarge();
			}

			if (await _images.Normalize(file.Content, file.Name, kind, ct) is not { } image)
			{
				return AssetFailure("InvalidImage", AppStrings.Errors.Themes.InvalidImage());
			}

			if (image.Length > ThemePackageLimits.MaxAssetBytes)
			{
				return AssetTooLarge();
			}

			return _assets.Add(image, kind) is { } name
				? new UploadThemeAssetResponse { Success = true, File = name }
				: AssetFailure("InvalidImage", AppStrings.Errors.Themes.InvalidImage());
		}
		catch (BadHttpRequestException exception)
			when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return AssetTooLarge();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A theme image could not be saved");
			return AssetFailure("NotSaved", AppStrings.Errors.Themes.NotSaved());
		}
	}

	[HttpGet("/api/theme-assets/{name}")]
	[Authorize(Policy = AuthPolicies.ClientAccess)]
	public IActionResult GetAsset(string name)
	{
		if (_assets.OpenRead(name) is not { } content)
		{
			Response.Headers.CacheControl = "no-store";
			return NotFound();
		}

		Response.Headers.XContentTypeOptions = "nosniff";
		Response.Headers.CacheControl = "private, max-age=31536000, immutable";
		return File(content, name.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "image/jpeg");
	}

	[HttpDelete("{themeId}")]
	public async Task<DeleteThemeResponse> Delete(string themeId, CancellationToken ct)
	{
		var active = (await _preferences.GetAppearance()).Theme?.Id;
		try
		{
			if (!_themes.Delete(themeId))
			{
				return DeleteFailure();
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Theme {ThemeId} could not be deleted", LogText.Neutralize(themeId));
			return DeleteFailure();
		}

		if (active == themeId)
		{
			await Publish(await _preferences.SetTheme(BuiltInThemes.MacroDeck3), ct);
		}

		await AnnounceChange(ct);
		return new DeleteThemeResponse { Success = true };
	}

	private async Task<ImportThemeResponse> Stored(ThemeImportResult result, CancellationToken ct)
	{
		if (result.Theme is not { } theme)
		{
			return ImportFailure($"{result.Rejection}", Describe(result.Rejection));
		}

		await PublishIfActive(theme.Id, ct);
		await AnnounceChange(ct);
		return new ImportThemeResponse
		{
			Success = true,
			Theme = ThemeModel.From(theme, false, _themes.Source(theme.Id)?.Document.Preview),
			Replaced = result.Replaced,
			IgnoredValues = result.IgnoredPaths.ToList()
		};
	}

	private async Task AnnounceChange(CancellationToken ct)
	{
		await _ui.SendToGroup(UiAdminGroups.Admin, new ThemesChangedEvent(), ct);
	}

	private async Task PublishIfActive(string themeId, CancellationToken ct)
	{
		var appearance = await _preferences.GetAppearance();
		if (appearance.Theme?.Id == themeId)
		{
			await Publish(appearance, ct);
		}
	}

	private async Task Publish(AppearanceSettings appearance, CancellationToken ct)
	{
		await _mediator.Publish(new AppearanceChangedNotification(appearance), ct);
	}

	private async Task<(string Name, byte[] Content)?> ReadFirstFile(CancellationToken ct)
	{
		if (IconUploadReader.TryReadFiles(Request, ct) is not { } files)
		{
			return null;
		}

		await foreach (var file in files.WithCancellation(ct))
		{
			using var buffer = new MemoryStream();
			await file.Content.CopyToAsync(buffer, ct);
			return (file.FileName, buffer.ToArray());
		}

		return null;
	}

	private static UploadThemeAssetResponse AssetTooLarge()
	{
		return AssetFailure("TooLarge",
			AppStrings.Errors.Themes.ImageTooLarge(ThemePackageLimits.MaxAssetBytes / Mebibyte));
	}

	private static UploadThemeAssetResponse AssetFailure(string code, LocalizedText message)
	{
		return new UploadThemeAssetResponse { Error = new TransportError { Code = code, Message = message } };
	}

	private static ImportThemeResponse ImportFailure(string code, LocalizedText message)
	{
		return new ImportThemeResponse
		{
			Success = false,
			Error = new TransportError { Code = code, Message = message }
		};
	}

	private static DeleteThemeResponse DeleteFailure()
	{
		return new DeleteThemeResponse
		{
			Success = false,
			Error = new TransportError { Code = "NotDeleted", Message = AppStrings.Errors.Themes.NotDeleted() }
		};
	}

	private static LocalizedText Describe(ThemeRejection? rejection)
	{
		return rejection switch
		{
			ThemeRejection.TooLarge => AppStrings.Errors.Themes.TooLarge(ThemeDocumentReader.MaxBytes / 1024),
			ThemeRejection.InvalidId => AppStrings.Errors.Themes.InvalidId(),
			ThemeRejection.ReservedId => AppStrings.Errors.Themes.ReservedId(),
			ThemeRejection.InvalidName => AppStrings.Errors.Themes.InvalidName(ThemeDocumentReader.MaxNameLength),
			ThemeRejection.InvalidSchemaVersion => AppStrings.Errors.Themes.InvalidSchemaVersion(),
			ThemeRejection.NewerSchemaVersion => AppStrings.Errors.Themes.NewerSchemaVersion(),
			ThemeRejection.InvalidPackage => AppStrings.Errors.Themes.InvalidPackage(),
			ThemeRejection.NewerPackageVersion => AppStrings.Errors.Themes.NewerSchemaVersion(),
			ThemeRejection.PackageTooLarge => AppStrings.Errors.Themes.PackageTooLarge(),
			ThemeRejection.AssetsTooLarge =>
				AppStrings.Errors.Themes.AssetsTooLarge(ThemePackageLimits.MaxThemeAssetBytes / Mebibyte),
			_ => AppStrings.Errors.Themes.NotATheme()
		};
	}
}
