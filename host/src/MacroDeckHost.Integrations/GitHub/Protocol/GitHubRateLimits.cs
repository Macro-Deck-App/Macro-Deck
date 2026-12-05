using System.Globalization;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed class GitHubRateLimits
{
	public static readonly TimeSpan SecondaryLimitDelay = TimeSpan.FromSeconds(60);

	private readonly TimeProvider _time;
	private readonly Lock _sync = new();
	private readonly Dictionary<GitHubRateBucket, GitHubRateLimitState> _buckets = [];

	public GitHubRateLimits(TimeProvider time)
	{
		_time = time;
	}

	public static GitHubRateBucket? ParseResource(string? resource)
	{
		return resource switch
		{
			"core" => GitHubRateBucket.Core,
			"search" or "code_search" => GitHubRateBucket.Search,
			"graphql" => GitHubRateBucket.GraphQl,
			_ => null
		};
	}

	public GitHubRateLimitState State(GitHubRateBucket bucket)
	{
		lock (_sync)
		{
			return _buckets.GetValueOrDefault(bucket) ?? new GitHubRateLimitState(null, null, null);
		}
	}

	public void ThrowIfBlocked(GitHubRateBucket bucket)
	{
		var now = _time.GetUtcNow();
		var state = State(bucket);
		if (state.BlockedUntil is { } until && until > now)
		{
			throw new GitHubException(GitHubFailureKind.RateLimited,
				$"GitHub asked to wait until {until:O} before the next {bucket} request.",
				bucket: bucket,
				retryAfter: until - now);
		}
	}

	public void Record(GitHubRateBucket bucket, int? remaining, DateTimeOffset? reset)
	{
		lock (_sync)
		{
			var current = _buckets.GetValueOrDefault(bucket) ?? new GitHubRateLimitState(null, null, null);
			var blocked = current.BlockedUntil;
			if (remaining is <= 0 && reset is { } resetAt && resetAt > _time.GetUtcNow())
			{
				blocked = Later(blocked, resetAt);
			}

			_buckets[bucket] = new GitHubRateLimitState(remaining ?? current.Remaining,
				reset ?? current.Reset,
				blocked);
		}
	}

	public TimeSpan Block(GitHubRateBucket bucket, TimeSpan delay)
	{
		lock (_sync)
		{
			var current = _buckets.GetValueOrDefault(bucket) ?? new GitHubRateLimitState(null, null, null);
			var until = _time.GetUtcNow() + delay;
			_buckets[bucket] = current with { BlockedUntil = Later(current.BlockedUntil, until) };
			return delay;
		}
	}

	public static DateTimeOffset? ParseReset(string? epochSeconds)
	{
		return long.TryParse(epochSeconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
			? DateTimeOffset.FromUnixTimeSeconds(seconds)
			: null;
	}

	private static DateTimeOffset Later(DateTimeOffset? current, DateTimeOffset candidate)
	{
		return current is { } value && value > candidate ? value : candidate;
	}
}
