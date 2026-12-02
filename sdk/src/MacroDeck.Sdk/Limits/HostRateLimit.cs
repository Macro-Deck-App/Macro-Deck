namespace MacroDeck.Sdk.Limits;

/// <summary>
/// One per-plugin token bucket Macro Deck applies to calls a plugin makes into it: up to <see cref="Burst" />
/// calls at once, refilled at <see cref="PerSecond" /> calls a second. Counts host calls, not SDK
/// operations; see <see cref="HostRateLimits" /> for what each SDK member costs. A call past the bucket is
/// refused as rate limited and can be retried later.
/// </summary>
/// <param name="Burst">How many calls the bucket holds when full.</param>
/// <param name="PerSecond">How many calls the bucket regains every second.</param>
public sealed record HostRateLimit(int Burst, int PerSecond);
