using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Infrastructure.OptionsSources;

namespace MacroDeckHost.Tests.UnitTests.OptionsSources;

[TestFixture]
public class FontsOptionsSourceTests
{
	[Test]
	public async Task A_machine_with_ten_thousand_faces_gets_a_bounded_first_page()
	{
		var source = new FontsOptionsSource(new Catalog(10_000));

		var result = await source.GetOptionsAsync(null, CancellationToken.None);

		Assert.That(result.Options, Has.Count.LessThanOrEqualTo(2000));
	}

	[Test]
	public async Task A_family_beyond_the_first_page_is_found_by_typing_its_name()
	{
		var source = new FontsOptionsSource(new Catalog(10_000));

		var result = await source.GetOptionsAsync("family 09876", CancellationToken.None);

		Assert.That(result.Options.Select(option => option.Value),
			Is.EqualTo(new[] { FaceId(9_876) }));
	}

	[Test]
	public async Task A_saved_face_beyond_the_first_page_is_found_by_its_id()
	{
		var source = new FontsOptionsSource(new Catalog(10_000));

		var result = await source.GetOptionsAsync(FaceId(9_999), CancellationToken.None);

		Assert.That(result.Options.Select(option => option.Value), Is.EqualTo(new[] { FaceId(9_999) }));
	}

	[Test]
	public async Task A_machine_with_few_faces_still_gets_every_face()
	{
		var source = new FontsOptionsSource(new Catalog(3));

		var result = await source.GetOptionsAsync(null, CancellationToken.None);

		Assert.That(result.Options, Has.Count.EqualTo(3));
	}

	private static string Family(int index)
	{
		return $"Family {index:D5}";
	}

	private static string FaceId(int index)
	{
		return FontFaceIdentity.Build(Family(index), 400, 100, "upright");
	}

	private sealed class Catalog : IFontCatalog
	{
		private readonly List<FontFaceInfo> _faces;

		public Catalog(int count)
		{
			_faces = Enumerable.Range(0, count)
				.Select(index => new FontFaceInfo(FaceId(index), Family(index), 400, 100, "upright", "Regular", true))
				.ToList();
		}

		public IReadOnlyList<FontFaceInfo> GetFaces()
		{
			return _faces;
		}

		public byte[]? GetFaceFile(string faceId)
		{
			return null;
		}
	}
}
