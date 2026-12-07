using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Tests.UnitTests.Api;

[TestFixture]
public class DeviceIconControllerTests
{
	private readonly InMemoryDeviceIconRepository _icons = new();

	private DeviceIconController CreateController(string? ifNoneMatch = null)
	{
		var controller = new DeviceIconController(_icons);
		var httpContext = new DefaultHttpContext();
		if (ifNoneMatch is not null)
		{
			httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;
		}

		controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
		return controller;
	}

	[SetUp]
	public void SetUp()
	{
		_icons.Icons.Clear();
	}

	[Test]
	public async Task A_device_without_an_icon_is_not_found()
	{
		var result = await CreateController().GetIcon(Guid.NewGuid());

		Assert.That(result, Is.InstanceOf<NotFoundResult>());
	}

	[Test]
	public async Task An_icon_is_served_with_its_own_type_and_never_sniffed_into_something_else()
	{
		var id = Guid.NewGuid();
		await _icons.Save(id, "image/png", [1, 2, 3]);
		var controller = CreateController();

		var result = await controller.GetIcon(id);

		Assert.Multiple(() =>
		{
			Assert.That(result, Is.InstanceOf<FileContentResult>());
			Assert.That(((FileContentResult)result).ContentType, Is.EqualTo("image/png"));
			Assert.That(((FileContentResult)result).FileContents, Is.EqualTo(new byte[] { 1, 2, 3 }));
			Assert.That(controller.Response.Headers.XContentTypeOptions.ToString(), Is.EqualTo("nosniff"));
			Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-cache"));
		});
	}

	[Test]
	public async Task An_icon_is_never_served_for_another_device()
	{
		await _icons.Save(Guid.NewGuid(), "image/png", [1, 2, 3]);

		var result = await CreateController().GetIcon(Guid.NewGuid());

		Assert.That(result, Is.InstanceOf<NotFoundResult>());
	}

	[Test]
	public async Task A_client_holding_the_current_icon_gets_not_modified_and_a_new_icon_changes_the_tag()
	{
		var id = Guid.NewGuid();
		await _icons.Save(id, "image/png", [1, 2, 3]);
		var first = CreateController();
		await first.GetIcon(id);
		var etag = first.Response.Headers.ETag.ToString();

		var unchanged = await CreateController(etag).GetIcon(id);
		await _icons.Save(id, "image/png", [9, 9]);
		var changed = await CreateController(etag).GetIcon(id);

		Assert.Multiple(() =>
		{
			Assert.That(((StatusCodeResult)unchanged).StatusCode, Is.EqualTo(StatusCodes.Status304NotModified));
			Assert.That(changed, Is.InstanceOf<FileContentResult>());
		});
	}
}
