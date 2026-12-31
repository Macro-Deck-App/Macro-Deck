namespace MacroDeckHost.Application.Store.Reviews;

public sealed record StorePlatformOptions
{
	public static readonly Uri DefaultBaseUrl = new("https://api.macro-deck.app/");

	public static readonly StorePlatformOptions Default = new();

	public const int MaxIdsPerRequest = 100;

	public Uri BaseUrl { get; init; } = DefaultBaseUrl;

	public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(10);

	public TimeSpan RatingsCacheLifetime { get; init; } = TimeSpan.FromSeconds(60);
}
