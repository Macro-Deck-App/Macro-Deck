using System.Text;
using System.Text.Json;

namespace MacroDeckHost.Application.Mcp.Assets;

public sealed record McpPicture(byte[]? Content, string? Extension, string? ImageId, string? Path, string? Error)
{
	public static McpPicture Refused(string path, string error)
	{
		return new McpPicture(null, null, null, path, error);
	}
}

public static class McpPictureInput
{
	public const int MaxInlineBytes = 2 * 1024 * 1024;

	public static McpPicture Inline(string? svg, string? base64)
	{
		var path = svg is not null ? "svg" : "base64";
		if (Decode(svg, base64) is not { } content)
		{
			return McpPicture.Refused(path, "base64 must be the Base64 text of a picture.");
		}

		if (content.Length > MaxInlineBytes)
		{
			return McpPicture.Refused(path,
				"A picture inside a call can be at most 2 MiB. Call add_image without content to get an upload link.");
		}

		return McpPictureFormat.ExtensionOf(content) is { } extension
			&& (svg is null || extension == McpPictureFormat.Svg)
				? new McpPicture(content, extension, null, path, null)
				: McpPicture.Refused(path, McpPictureTexts.Describe(McpImageRejection.Unreadable));
	}

	public static McpPicture FromData(JsonElement? data, IMcpImageStore images, Guid tokenId)
	{
		var svg = McpChangeData.Str(data, "svg");
		var base64 = McpChangeData.Str(data, "base64");
		var imageId = McpChangeData.Str(data, "imageId");
		if (new[] { svg, base64, imageId }.Count(value => value is not null) != 1)
		{
			return McpPicture.Refused("svg", "Give the picture as exactly one of svg, base64 or imageId.");
		}

		if (imageId is null)
		{
			return Inline(svg, base64);
		}

		return images.Find(tokenId, imageId) is { } image && images.Read(tokenId, imageId) is { } content
			? new McpPicture(content, image.Extension, image.Id, "imageId", null)
			: McpPicture.Refused("imageId", Missing(images, tokenId, imageId));
	}

	public static string Missing(IMcpImageStore images, Guid tokenId, string imageId)
	{
		return images.AwaitsUpload(tokenId, imageId)
			? "The picture for this imageId has not been uploaded yet."
			: "No picture with this imageId. Pictures from add_image can be used for one hour.";
	}

	private static byte[]? Decode(string? svg, string? base64)
	{
		if (svg is not null)
		{
			return Encoding.UTF8.GetBytes(svg);
		}

		try
		{
			return Convert.FromBase64String(base64 ?? string.Empty);
		}
		catch (FormatException)
		{
			return null;
		}
	}
}
