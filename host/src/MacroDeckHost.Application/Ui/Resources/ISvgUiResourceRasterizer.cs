namespace MacroDeckHost.Application.Ui.Resources;

public enum SvgRasterizationOutcome
{
	Rasterized,

	Refused,

	Busy
}

public sealed record SvgRasterization(SvgRasterizationOutcome Outcome, byte[]? Png = null, string? Reason = null)
{
	public static SvgRasterization Refused(string reason)
	{
		return new SvgRasterization(SvgRasterizationOutcome.Refused, null, reason);
	}

	public static SvgRasterization Busy { get; } = new(SvgRasterizationOutcome.Busy);
}

public interface ISvgUiResourceRasterizer
{
	SvgRasterization Rasterize(ReadOnlyMemory<byte> svg);
}
