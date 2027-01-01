using MacroDeck.Localization;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Localization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Mcp;

public static class McpImageUploadPage
{
	private const string FormFileField = "picture";
	private const string FormNonceField = "nonce";
	private const int Mebibyte = 1024 * 1024;
	private const long MaxRequestBytes = McpImageStore.MaxImageBytes + Mebibyte;

	public static void MapMcpImageUploadPage(this IEndpointRouteBuilder endpoints)
	{
		var limit = new RequestSizeLimitAttribute(MaxRequestBytes);
		endpoints.MapGet(McpPaths.ImageUpload + "/{id}", Show).AllowAnonymous();
		endpoints.MapPost(McpPaths.ImageUpload + "/{id}", Submit)
			.AllowAnonymous()
			.DisableAntiforgery()
			.WithMetadata(limit);
		endpoints.MapPut(McpPaths.ImageUpload + "/{id}", Receive)
			.AllowAnonymous()
			.DisableAntiforgery()
			.WithMetadata(limit);
	}

	private static async Task Show(
		string id,
		HttpContext context,
		IMcpImageStore images,
		IAppPreferenceService preferences,
		ILocalizationResolver resolver)
	{
		var culture = (await preferences.GetLocalization()).Culture;
		if (images.FindUpload(id) is { } upload)
		{
			await WriteForm(context, images, resolver, culture, upload, null);
			return;
		}

		await WriteInvalid(context, resolver, culture);
	}

	private static async Task Submit(
		string id,
		HttpContext context,
		IMcpImageStore images,
		IAppPreferenceService preferences,
		ILocalizationResolver resolver)
	{
		var culture = (await preferences.GetLocalization()).Culture;
		if (!context.Request.HasFormContentType || images.Claim(id) is not { } upload)
		{
			await WriteInvalid(context, resolver, culture);
			return;
		}

		LocalizedString? error;
		try
		{
			var options = new FormOptions { MultipartBodyLengthLimit = MaxRequestBytes };
			var form = await context.Request.ReadFormAsync(options, context.RequestAborted);
			if (!images.HasFormNonce(upload, form[FormNonceField].ToString()))
			{
				await WriteInvalid(context, resolver, culture);
				return;
			}

			error = form.Files.GetFile(FormFileField) is { Length: > 0 } file
				? await Store(images, upload, file, context.RequestAborted)
				: AppStrings.Mcp.ImageUpload.MissingFile();
		}
		catch (Exception exception) when (IsTooLarge(exception))
		{
			error = Describe(McpImageRejection.TooLarge);
		}
		finally
		{
			images.Release(upload);
		}

		if (error is not null)
		{
			await WriteForm(context, images, resolver, culture, upload, error);
			return;
		}

		var heading = resolver.Resolve(AppStrings.Mcp.ImageUpload.SavedHeading(), culture);
		var message = resolver.Resolve(AppStrings.Mcp.SecretEntry.SavedMessage(upload.ClientName), culture);
		await McpPage.Write(context,
			heading,
			$"<h1>{McpPage.Encode(heading)}</h1><p>{McpPage.Encode(message)}</p>",
			StatusCodes.Status200OK);
	}

	// For the client itself, which holds the link but no form: the link is the permission.
	private static async Task<IResult> Receive(string id, HttpContext context, IMcpImageStore images)
	{
		if (images.Claim(id) is not { } upload)
		{
			return Failure(StatusCodes.Status404NotFound,
				McpToolErrors.NotFound,
				"This upload link was already used or has expired.");
		}

		try
		{
			using var content = new MemoryStream();
			await context.Request.Body.CopyToAsync(content, context.RequestAborted);
			var result = await images.Upload(upload, content.ToArray(), context.RequestAborted);
			return result.Image is { } image
				? Results.Json(new { imageId = image.Id, expiresAt = image.ExpiresAt })
				: Failure(result.Rejection == McpImageRejection.TooLarge
						? StatusCodes.Status413PayloadTooLarge
						: StatusCodes.Status400BadRequest,
					"INVALID_IMAGE",
					McpPictureTexts.Describe(result.Rejection));
		}
		catch (Exception exception) when (IsTooLarge(exception))
		{
			return Failure(StatusCodes.Status413PayloadTooLarge,
				"INVALID_IMAGE",
				McpPictureTexts.Describe(McpImageRejection.TooLarge));
		}
		finally
		{
			images.Release(upload);
		}
	}

	private static async Task<LocalizedString?> Store(
		IMcpImageStore images,
		McpImageUpload upload,
		IFormFile file,
		CancellationToken cancellationToken)
	{
		if (file.Length > McpImageStore.MaxImageBytes)
		{
			return Describe(McpImageRejection.TooLarge);
		}

		using var content = new MemoryStream((int)file.Length);
		await file.CopyToAsync(content, cancellationToken);
		var result = await images.Upload(upload, content.ToArray(), cancellationToken);
		return result.Image is null ? Describe(result.Rejection) : null;
	}

	private static LocalizedString Describe(McpImageRejection? rejection)
	{
		return rejection switch
		{
			McpImageRejection.TooLarge =>
				AppStrings.Errors.Themes.ImageTooLarge(McpImageStore.MaxImageBytes / Mebibyte),
			McpImageRejection.StoreFull or McpImageRejection.NotStored => AppStrings.Mcp.ImageUpload.NotStored(),
			_ => AppStrings.Mcp.ImageUpload.Unusable()
		};
	}

	private static bool IsTooLarge(Exception exception)
	{
		return exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }
			or InvalidDataException;
	}

	private static IResult Failure(int status, string code, string message)
	{
		return Results.Json(new { error = new { code, message } }, statusCode: status);
	}

	private static async Task WriteForm(
		HttpContext context,
		IMcpImageStore images,
		ILocalizationResolver resolver,
		string culture,
		McpImageUpload upload,
		LocalizedString? error)
	{
		if (images.IssueFormNonce(upload.Id) is not { } nonce)
		{
			await WriteInvalid(context, resolver, culture);
			return;
		}

		var title = resolver.Resolve(AppStrings.Mcp.ImageUpload.PageTitle(), culture);
		var lead = resolver.Resolve(AppStrings.Mcp.ImageUpload.Lead(upload.ClientName), culture);
		var fileLabel = resolver.Resolve(AppStrings.Mcp.ImageUpload.FileLabel(McpImageStore.MaxImageBytes / Mebibyte),
			culture);
		var submit = resolver.Resolve(AppStrings.Mcp.ImageUpload.SubmitAction(), culture);
		var errorLine = error is { } text
			? $"<p class=\"error\" role=\"alert\">{McpPage.Encode(resolver.Resolve(text, culture))}</p>"
			: string.Empty;
		string[] parts =
		[
			$"<h1>{McpPage.Encode(title)}</h1><p>{McpPage.Encode(lead)}</p>",
			$"<form method=\"post\" enctype=\"multipart/form-data\" "
			+ $"action=\"{McpPaths.ImageUpload}/{McpPage.Encode(upload.Id)}\">",
			$"<input type=\"hidden\" name=\"{FormNonceField}\" value=\"{McpPage.Encode(nonce)}\">",
			$"<label for=\"{FormFileField}\">{McpPage.Encode(fileLabel)}</label>",
			$"<input id=\"{FormFileField}\" name=\"{FormFileField}\" type=\"file\" required "
			+ "accept=\".svg,.png,.jpg,.jpeg,.webp,.gif\">",
			errorLine,
			$"<button type=\"submit\">{McpPage.Encode(submit)}</button></form>"
		];

		await McpPage.Write(context, title, string.Concat(parts), StatusCodes.Status200OK);
	}

	private static Task WriteInvalid(HttpContext context, ILocalizationResolver resolver, string culture)
	{
		var heading = resolver.Resolve(AppStrings.Mcp.SecretEntry.InvalidHeading(), culture);
		return McpPage.Write(context,
			heading,
			$"<h1>{McpPage.Encode(heading)}</h1>"
			+ $"<p>{McpPage.Encode(resolver.Resolve(AppStrings.Mcp.ImageUpload.InvalidMessage(), culture))}</p>",
			StatusCodes.Status404NotFound);
	}
}
