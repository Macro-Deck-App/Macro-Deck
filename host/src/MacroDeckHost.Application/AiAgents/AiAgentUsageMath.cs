using MacroDeck.Sdk.AiAgents;

namespace MacroDeckHost.Application.AiAgents;

public static class AiAgentUsageMath
{
	public static double? UsedPercent(AiAgentUsageLimit limit)
	{
		ArgumentNullException.ThrowIfNull(limit);

		if (limit.UsedPercent is { } percent)
		{
			return Math.Max(0, percent);
		}

		return Total(limit) is { } total and > 0 && Used(limit) is { } used
			? Math.Max(0, (double)(used / total) * 100)
			: null;
	}

	public static decimal? Total(AiAgentUsageLimit limit)
	{
		ArgumentNullException.ThrowIfNull(limit);

		return limit.Limit ?? limit.Used + limit.Remaining;
	}

	public static decimal? Used(AiAgentUsageLimit limit)
	{
		ArgumentNullException.ThrowIfNull(limit);

		return limit.Used ?? Difference(limit.Limit, limit.Remaining);
	}

	public static decimal? Remaining(AiAgentUsageLimit limit)
	{
		ArgumentNullException.ThrowIfNull(limit);

		return limit.Remaining ?? Difference(limit.Limit, limit.Used);
	}

	private static decimal? Difference(decimal? total, decimal? part)
	{
		return total is { } a && part is { } b ? Math.Max(0, a - b) : null;
	}
}
