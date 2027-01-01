using System.Net;
using System.Net.Sockets;
using System.Text;
using MacroDeckHost.Infrastructure.Icons;
using MacroDeckHost.Tests.UnitTests.Themes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MacroDeckHost.Tests.UnitTests.Icons;

public class SvgExternalReferenceTests
{
	private const string Head = "<svg xmlns=\"http://www.w3.org/2000/svg\" "
		+ "xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"16\" height=\"16\"";

	private string _file = null!;
	private TcpListener _listener = null!;
	private int _requests;

	[SetUp]
	public void SetUp()
	{
		_file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");
		File.WriteAllBytes(_file, ThemeTestFiles.Png(16, 16));
		_listener = new TcpListener(IPAddress.Loopback, 0);
		_listener.Start();
		_requests = 0;
		_ = CountRequests();
	}

	[TearDown]
	public void TearDown()
	{
		_listener.Dispose();
		File.Delete(_file);
	}

	[TestCase("><image width=\"16\" height=\"16\" href=\"{0}\"/></svg>")]
	[TestCase("><image width=\"16\" height=\"16\" xlink:href=\"{0}\"/></svg>")]
	[TestCase("><filter id=\"f\"><feImage href=\"{0}\"/></filter>"
		+ "<rect width=\"16\" height=\"16\" filter=\"url(#f)\" fill=\"none\"/></svg>")]
	[TestCase("><use href=\"{0}#a\"/></svg>")]
	public void A_drawing_reads_no_file_and_no_address(string body)
	{
		var address = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/x.png";
		var file = new Uri(_file).AbsoluteUri;

		var withFile = Rasterize(body.Replace("{0}", file));
		var withoutFile = Rasterize(body.Replace("{0}", file + ".missing"));
		var withPath = Rasterize(body.Replace("{0}", _file));
		Rasterize(body.Replace("{0}", address));

		Assert.Multiple(() =>
		{
			Assert.That(withFile, Is.EqualTo(withoutFile), "a drawing must not even tell whether a file exists");
			Assert.That(ShowsPicture(withFile), Is.False);
			Assert.That(ShowsPicture(withPath), Is.False);
			Assert.That(Volatile.Read(ref _requests), Is.Zero);
		});
	}

	[Test]
	public void A_drawing_inside_a_drawing_reads_no_file()
	{
		var inner = Head + $"><image width=\"16\" height=\"16\" href=\"{new Uri(_file).AbsoluteUri}\"/></svg>";
		var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(inner));

		var png = Rasterize($"><image width=\"16\" height=\"16\" href=\"data:image/svg+xml;base64,{data}\"/></svg>");

		Assert.That(ShowsPicture(png), Is.False);
	}

	[Test]
	public void Pictures_inside_the_drawing_and_references_within_it_still_draw()
	{
		var data = Convert.ToBase64String(ThemeTestFiles.Png(16, 16));

		var embedded = Rasterize($"><image width=\"16\" height=\"16\" href=\"data:image/png;base64,{data}\"/></svg>");
		var referenced = Rasterize("><defs><rect id=\"r\" width=\"16\" height=\"16\" fill=\"#0a141e\"/></defs>"
			+ "<use href=\"#r\"/></svg>");

		Assert.Multiple(() =>
		{
			Assert.That(ShowsPicture(embedded), Is.True);
			Assert.That(ShowsPicture(referenced), Is.True);
		});
	}

	private async Task CountRequests()
	{
		try
		{
			while (true)
			{
				using var client = await _listener.AcceptTcpClientAsync();
				Interlocked.Increment(ref _requests);
			}
		}
		catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
		{
		}
	}

	private static byte[]? Rasterize(string body)
	{
		return SvgRasterizer.TryRasterize(Encoding.UTF8.GetBytes(Head + body), 16);
	}

	// The color of the test picture.
	private static bool ShowsPicture(byte[]? png)
	{
		if (png is null)
		{
			return false;
		}

		using var image = Image.Load<Rgba32>(png);
		return Enumerable.Range(0, image.Width * image.Height)
			.Any(index => image[index % image.Width, index / image.Width] == new Rgba32(10, 20, 30, 255));
	}
}
