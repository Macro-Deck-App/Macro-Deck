using MacroDeckHost.Application.Rendering;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class TestFontCatalog : IFontCatalog
{
	private readonly List<FontFaceInfo> _faces;

	public TestFontCatalog(params FontFaceInfo[] faces)
	{
		_faces = faces.ToList();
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
