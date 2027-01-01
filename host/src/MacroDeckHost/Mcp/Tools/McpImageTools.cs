using System.ComponentModel;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Mcp;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Application.Themes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace MacroDeckHost.Mcp.Tools;

public sealed record McpAddImageResult(string ImageId, string? UploadUrl, DateTime ExpiresAt);

[McpServerToolType]
public sealed class McpImageTools
{
	public const string InvalidImage = "INVALID_IMAGE";
	public const string UploadUnavailable = "UPLOAD_UNAVAILABLE";
	public const int MinViewSize = 16;
	public const int MaxViewSize = 1024;
	public const int DefaultViewSize = 256;

	private const string PngContentType = "image/png";
	private const string PngFileName = "picture.png";

	private readonly IMcpImageStore _images;
	private readonly IIconService _icons;
	private readonly IThemeAssetStore _themeAssets;
	private readonly IThemeImageProcessor _processor;
	private readonly IHttpContextAccessor _httpContext;

	public McpImageTools(
		IMcpImageStore images,
		IIconService icons,
		IThemeAssetStore themeAssets,
		IThemeImageProcessor processor,
		IHttpContextAccessor httpContext)
	{
		_images = images;
		_icons = icons;
		_themeAssets = themeAssets;
		_processor = processor;
		_httpContext = httpContext;
	}

	[McpServerTool(Name = "add_image", Title = "Add image", Destructive = false, UseStructuredContent = true)]
	[Description("Hands Macro Deck a picture (SVG, PNG, JPEG, WebP or GIF) for an icon or a theme and returns its "
		+ "imageId for apply_changes, usable for one hour. Pass svg or base64 for a picture up to 2 MiB. Pass "
		+ "neither for a larger file: the result then has an uploadUrl that works once for 10 minutes. Send the raw "
		+ "file to it with HTTP PUT, or ask the user to open it in a browser and choose the file. Macro Deck never "
		+ "reads a file path or downloads an address given to it.")]
	public async Task<McpAddImageResult> AddImage(
		McpServer server,
		RequestContext<CallToolRequestParams> context,
		[Description("Optional: the picture as SVG text.")]
		string? svg = null,
		[Description("Optional: the picture file as Base64 text.")]
		string? base64 = null,
		CancellationToken cancellationToken = default)
	{
		var tokenId = McpConsent.TokenId(context);
		if (svg is not null && base64 is not null)
		{
			throw McpToolErrors.Create(McpToolErrors.InvalidArgument, "Pass svg or base64, not both.");
		}

		if (svg is null && base64 is null)
		{
			return CreateUpload(server, context, tokenId);
		}

		var picture = McpPictureInput.Inline(svg, base64);
		if (picture.Content is not { } content)
		{
			throw McpToolErrors.Create(InvalidImage, picture.Error ?? string.Empty);
		}

		var added = await _images.Add(tokenId, content, cancellationToken);
		return added.Image is { } image
			? new McpAddImageResult(image.Id, null, image.ExpiresAt)
			: throw McpToolErrors.Create(InvalidImage, McpPictureTexts.Describe(added.Rejection));
	}

	[McpServerTool(Name = "view_image", Title = "View image", ReadOnly = true, Idempotent = true)]
	[Description("Shows an icon, a picture of a theme or a picture added with add_image. An animation is shown as "
		+ "its first frame.")]
	public async Task<ImageContentBlock> ViewImage(
		RequestContext<CallToolRequestParams> context,
		[Description("icon, themeImage or image.")]
		string kind,
		[Description("The icon id from list, the file name in a theme document, or the imageId from add_image.")]
		string id,
		[Description("Optional: the longest edge in pixels, 16 to 1024.")]
		int size = DefaultViewSize,
		CancellationToken cancellationToken = default)
	{
		if (size is < MinViewSize or > MaxViewSize)
		{
			throw McpToolErrors.Create(McpToolErrors.InvalidArgument,
				$"size must be {MinViewSize} to {MaxViewSize}.");
		}

		var picture = kind?.Trim().ToLowerInvariant() switch
		{
			"icon" => await Icon(id, size, cancellationToken),
			"themeimage" => _themeAssets.Read(id) is { } asset ? _processor.Preview(asset, PngFileName, size) : null,
			"image" => Added(McpConsent.TokenId(context), id, size),
			_ => throw McpToolErrors.Create(McpToolErrors.InvalidArgument, "kind must be icon, themeImage or image.")
		};

		return picture is not null
			? ImageContentBlock.FromBytes(picture, PngContentType)
			: throw McpToolErrors.Create(McpToolErrors.NotFound, "There is no such picture to show.");
	}

	private McpAddImageResult CreateUpload(
		McpServer server,
		RequestContext<CallToolRequestParams> context,
		Guid tokenId)
	{
		if (McpPageUrl.Origin(_httpContext.HttpContext) is not { } origin)
		{
			throw McpToolErrors.Create(UploadUnavailable, "The upload page is not available.");
		}

		var clientName = server.ClientInfo?.Name is { Length: > 0 } name
			? name
			: context.User?.FindFirst(McpClaimTypes.TokenName)?.Value ?? string.Empty;
		var upload = _images.CreateUpload(tokenId, clientName);
		return new McpAddImageResult(upload.ImageId,
			$"{origin}{McpPaths.ImageUpload}/{upload.Id}",
			upload.ExpiresAt);
	}

	private async Task<byte[]?> Icon(string id, int size, CancellationToken cancellationToken)
	{
		if (!Guid.TryParse(id, out var iconId))
		{
			return null;
		}

		var result = await _icons.GetImage(iconId, size, false, true, cancellationToken);
		if (result.Data is not { } image)
		{
			return null;
		}

		await using var content = image.Content;
		using var buffer = new MemoryStream();
		await content.CopyToAsync(buffer, cancellationToken);
		return _processor.Preview(buffer.ToArray(), PngFileName, size);
	}

	private byte[]? Added(Guid tokenId, string id, int size)
	{
		return _images.Find(tokenId, id) is { } image && _images.Read(tokenId, id) is { } content
			? _processor.Preview(content, image.FileName, size)
			: null;
	}
}
