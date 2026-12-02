using MacroDeckHost.Application.Ui.Resources;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class StubSvgRasterizer(Func<ReadOnlyMemory<byte>, SvgRasterization> rasterize)
	: ISvgUiResourceRasterizer
{
	private int _calls;

	public int Calls => Volatile.Read(ref _calls);

	public SvgRasterization Rasterize(ReadOnlyMemory<byte> svg)
	{
		Interlocked.Increment(ref _calls);
		return rasterize(svg);
	}
}
