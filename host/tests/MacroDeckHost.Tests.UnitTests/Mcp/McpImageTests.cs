using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.Themes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SixLabors.ImageSharp;

namespace MacroDeckHost.Tests.UnitTests.Mcp;

public partial class McpEndpointTests
{
	[Test]
	public async Task A_client_uploads_a_picture_once_and_uses_it_for_an_icon()
	{
		await using var client = await ConnectWithIcons();
		var (packId, _) = await CreatePackWithIcon(client);
		var link = await RequestUpload(client);
		var path = new Uri(link.Url).PathAndQuery;

		var early = await Apply(client, [IconFrom(packId, link.ImageId)]);
		var upload = await Upload(path, ThemeTestFiles.Png(64, 32));
		var again = await Upload(path, ThemeTestFiles.Png(3));
		var created = await Apply(client, [IconFrom(packId, link.ImageId)]);
		var icon = await Get(client, "icons", Created(created, "icon"));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(Codes(early), Is.EqualTo(new[] { "INVALID_IMAGE" }));
			Assert.That(upload.StatusCode, Is.EqualTo(HttpStatusCode.OK), await upload.Content.ReadAsStringAsync());
			Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(icon.GetProperty("width").GetInt32(), Is.EqualTo(64));
		});
	}

	[Test]
	public async Task The_user_chooses_a_picture_on_the_page_and_can_correct_a_wrong_file()
	{
		await using var client = await ConnectWithIcons();
		var link = await RequestUpload(client);
		var path = new Uri(link.Url).PathAndQuery;

		var page = await Send(HttpMethod.Get, path, FakeConnectionShape.LoopbackWithoutCredential);
		var html = await page.Content.ReadAsStringAsync();
		var wrong = await ChooseFile(path, NonceField().Match(html).Groups[1].Value, "hello"u8.ToArray());
		var wrongHtml = await wrong.Content.ReadAsStringAsync();
		var stale = await ChooseFile(path, new string('0', 32), ThemeTestFiles.Png());
		var right = await ChooseFile(path, NonceField().Match(wrongHtml).Groups[1].Value, ThemeTestFiles.Png());
		var after = await Send(HttpMethod.Get, path, FakeConnectionShape.LoopbackWithoutCredential);
		var picture = await View(client, "image", link.ImageId);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(html, Does.Contain("test-client"));
			Assert.That(wrongHtml, Does.Contain("role=\"alert\""));
			Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(right.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(picture.IsError, Is.Not.True);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task An_upload_link_expires_and_ends_with_its_token()
	{
		var token = await CreateToken();
		await using var client = await Connect(token.Plaintext, LegacyProtocol);
		var expiring = await RequestUpload(client);
		var revoked = await RequestUpload(client);
		_clock.Offset = TimeSpan.FromMinutes(11);
		HttpResponseMessage late;
		try
		{
			late = await Upload(new Uri(expiring.Url).PathAndQuery, ThemeTestFiles.Png());
		}
		finally
		{
			_clock.Offset = TimeSpan.Zero;
		}

		await Send(HttpMethod.Post, $"/api/mcp/tokens/{token.Id}/revoke", FakeConnectionShape.Loopback);
		var afterRevoke = await Upload(new Uri(revoked.Url).PathAndQuery, ThemeTestFiles.Png());

		await Assert.MultipleAsync(() =>
		{
			Assert.That(late.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(afterRevoke.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Another_website_cannot_use_an_upload_link()
	{
		await using var client = await ConnectWithIcons();
		var link = await RequestUpload(client);
		var path = new Uri(link.Url).PathAndQuery;

		var foreign = await Upload(path, ThemeTestFiles.Png(), "http://evil.example");
		var own = await Upload(path, ThemeTestFiles.Png());

		await Assert.MultipleAsync(() =>
		{
			Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_picture_belongs_to_the_client_that_added_it()
	{
		await using var client = await ConnectWithIcons();
		await using var other = await ConnectWithIcons();
		var added = await AddImage(client, new Dictionary<string, object?> { ["svg"] = NextSvg() });
		var imageId = added.StructuredContent!.Value.GetProperty("imageId").GetString()!;

		var own = await View(client, "image", imageId);
		var foreign = await View(other, "image", imageId);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(own.IsError, Is.Not.True);
			Assert.That(foreign.IsError, Is.True);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_large_file_is_accepted_up_to_the_limit_and_refused_above_it()
	{
		await using var client = await ConnectWithIcons();
		var link = await RequestUpload(client);
		var path = new Uri(link.Url).PathAndQuery;
		var large = new byte[40 * 1024 * 1024];
		ThemeTestFiles.Png().CopyTo(large, 0);

		var tooLarge = await Upload(path, new byte[McpImageStore.MaxImageBytes + 1]);
		var accepted = await Upload(path, large);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(tooLarge.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
			Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK), await accepted.Content.ReadAsStringAsync());
		});
	}

	[Test]
	public async Task A_picture_inside_a_call_has_its_own_smaller_limit()
	{
		await using var client = await ConnectWithIcons();
		var large = new byte[McpPictureInput.MaxInlineBytes + 1];
		ThemeTestFiles.Png().CopyTo(large, 0);

		var result = await AddImage(client,
			new Dictionary<string, object?> { ["base64"] = Convert.ToBase64String(large) });

		await Assert.MultipleAsync(() =>
		{
			Assert.That(result.IsError, Is.True);
			Assert.That(JsonSerializer.Serialize(result), Does.Contain("INVALID_IMAGE"));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task View_image_shows_an_icon_as_a_png_no_larger_than_asked()
	{
		await using var client = await ConnectWithIcons();
		var (_, iconId) = await CreatePackWithIcon(client);

		var result = await client.CallToolAsync("view_image",
			new Dictionary<string, object?> { ["kind"] = "icon", ["id"] = iconId, ["size"] = 48 });
		var block = result.Content.OfType<ImageContentBlock>().Single();
		using var image = Image.Load(block.DecodedData.ToArray());

		await Assert.MultipleAsync(() =>
		{
			Assert.That(block.MimeType, Is.EqualTo("image/png"));
			Assert.That(image.Metadata.DecodedImageFormat?.Name, Is.EqualTo("PNG"));
			Assert.That(Math.Max(image.Width, image.Height), Is.EqualTo(48));
			return Task.CompletedTask;
		});
	}

	private static object IconFrom(string packId, string imageId)
	{
		return Change("create", "icon", reference: "icon", data: new { iconPackId = packId, name = "Sent", imageId });
	}

	private static async Task<byte[]> ViewIcon(McpClient client, string iconId)
	{
		var result = await View(client, "icon", iconId);
		Assert.That(result.IsError, Is.Not.True, JsonSerializer.Serialize(result));
		return result.Content.OfType<ImageContentBlock>().Single().DecodedData.ToArray();
	}

	private static async Task<CallToolResult> View(McpClient client, string kind, string id)
	{
		return await client.CallToolAsync("view_image",
			new Dictionary<string, object?> { ["kind"] = kind, ["id"] = id });
	}

	private static async Task<CallToolResult> AddImage(McpClient client, Dictionary<string, object?> arguments)
	{
		return await client.CallToolAsync("add_image", arguments);
	}

	private static async Task<(string ImageId, string Url)> RequestUpload(McpClient client)
	{
		var result = await AddImage(client, []);
		Assert.That(result.IsError, Is.Not.True, JsonSerializer.Serialize(result));
		var content = result.StructuredContent!.Value;
		return (content.GetProperty("imageId").GetString()!, content.GetProperty("uploadUrl").GetString()!);
	}

	private async Task<HttpResponseMessage> Upload(string path, byte[] content, string? origin = null)
	{
		using var request = new HttpRequestMessage(HttpMethod.Put, path);
		request.Headers.Add(FakeConnectionStartupFilter.ShapeHeader,
			nameof(FakeConnectionShape.LoopbackWithoutCredential));
		if (origin is not null)
		{
			request.Headers.Add("Origin", origin);
		}

		request.Content = new ByteArrayContent(content);
		return await _client.SendAsync(request);
	}

	private async Task<HttpResponseMessage> ChooseFile(string path, string nonce, byte[] content)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, path);
		request.Headers.Add(FakeConnectionStartupFilter.ShapeHeader,
			nameof(FakeConnectionShape.LoopbackWithoutCredential));
		request.Headers.Add("Origin", "http://localhost");
		var file = new ByteArrayContent(content);
		file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
		request.Content = new MultipartFormDataContent
		{
			{ new StringContent(nonce), "nonce" },
			{ file, "picture", "picture.png" }
		};
		return await _client.SendAsync(request);
	}
}
