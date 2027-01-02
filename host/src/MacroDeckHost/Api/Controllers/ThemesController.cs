using System.Text.Json;
using MacroDeck.Localization;
using MacroDeckHost.Api.Support;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.Themes;
using MacroDeckHost.Auth;
using MacroDeckHost.Localization;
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

	private readonly IThemeCatalog _themes;
	private readonly IThemeManager _manager;
	private readonly IFontCatalog _fonts;
	private readonly IThemeAssetStore _assets;
	private readonly ILogger _logger;

	public ThemesController(
		IThemeCatalog themes,
		IThemeManager manager,
		IFontCatalog fonts,
		IThemeAssetStore assets,
		ILogger logger)
	{
		_themes = themes;
		_manager = manager;
		_fonts = fonts;
		_assets = assets;
		_logger = logger.ForContext<ThemesController>();
	}

	[HttpGet]
	public GetThemesResponse GetAll()
	{
		return new GetThemesResponse
		{
			Themes = _themes.List()
				.Select(entry => ThemeModel.From(entry.Theme, entry.BuiltIn, entry.Preview, entry.StorePackageId))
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
			StorePackageId = source.StorePackageId,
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
				Error = new TransportError
				{
					Code = $"{read.Rejection}",
					Message = ThemeRejectionTexts.Describe(read.Rejection)
				}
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
			return Stored(await _manager.Save(themeId, JsonSerializer.SerializeToUtf8Bytes(document), ct));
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
				? Stored(await _manager.Import(file.Content, ct))
				: ImportFailure("ValidationError", AppStrings.Errors.Common.MultipartBodyRequired());
		}
		catch (BadHttpRequestException exception)
			when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return ImportFailure($"{ThemeRejection.PackageTooLarge}",
				ThemeRejectionTexts.Describe(ThemeRejection.PackageTooLarge));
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
			return Stored(await _manager.Import(file.Data!, ct));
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

			var added = await _manager.AddAsset(file.Content, file.Name, kind, ct);
			return added.File is { } name
				? new UploadThemeAssetResponse { Success = true, File = name }
				: AssetFailure($"{added.Rejection}", ThemeRejectionTexts.Describe(added.Rejection));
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
		try
		{
			return await _manager.Delete(themeId, ct) ? new DeleteThemeResponse { Success = true } : DeleteFailure();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Theme {ThemeId} could not be deleted", LogText.Neutralize(themeId));
			return DeleteFailure();
		}
	}

	private ImportThemeResponse Stored(ThemeImportResult result)
	{
		return result.Theme is { } theme
			? new ImportThemeResponse
			{
				Success = true,
				Theme = ThemeModel.From(theme, false, _themes.Source(theme.Id)?.Document.Preview),
				Replaced = result.Replaced,
				IgnoredValues = result.IgnoredPaths.ToList()
			}
			: ImportFailure($"{result.Rejection}", ThemeRejectionTexts.Describe(result.Rejection));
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
		return AssetFailure($"{ThemeAssetRejection.TooLarge}",
			ThemeRejectionTexts.Describe(ThemeAssetRejection.TooLarge));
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
}
