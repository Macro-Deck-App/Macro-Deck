using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Identity;

namespace MacroDeckHost.Application.AiAgents;

public sealed record AiAgentSource(
	string IntegrationId,
	LocalizedText Name,
	bool HasSessions,
	bool HasSessionControl,
	bool HasInteractions,
	bool HasUsage,
	IAiAgentProvider Provider)
{
	public bool Has(AiAgentDataSection section)
	{
		return section switch
		{
			AiAgentDataSection.Sessions => HasSessions,
			AiAgentDataSection.Requests => HasInteractions,
			AiAgentDataSection.Usage => HasUsage,
			_ => false
		};
	}
}

public sealed record AiAgentRequestPage(IReadOnlyList<AiAgentRequest> Requests, bool Truncated);

public interface IRemoteAiAgentSource
{
	IReadOnlyList<string> AiAgentFeatures { get; }

	Task<AiAgentRequestPage> ReadRequestsAsync(CancellationToken cancellationToken);
}

public enum AiAgentRequestState
{
	Open,

	Sending,

	Unconfirmed
}

public enum AiAgentSectionState
{
	Loading,

	Ready,

	Failed
}

public sealed record AiAgentProviderEntry(
	string IntegrationId,
	LocalizedText Name,
	bool HasSessions,
	bool HasInteractions,
	bool HasUsage,
	AiAgentSectionState Sessions,
	AiAgentSectionState Requests,
	AiAgentSectionState Usage,
	bool HasMoreRequests,
	string? AccentColor = null);

public sealed record AiAgentSessionEntry(
	string Ref,
	string IntegrationId,
	LocalizedText ProviderName,
	AiAgentSession Session,
	bool IsStale)
{
	public bool AcceptsPrompts => !IsStale && Session.AcceptsPrompts;

	public IReadOnlyList<AiAgentSessionControl> Controls => IsStale ? [] : Session.SupportedControls;
}

public sealed record AiAgentRequestEntry(
	string Ref,
	string IntegrationId,
	LocalizedText ProviderName,
	string? SessionRef,
	AiAgentRequest Request,
	AiAgentRequestState State)
{
	public bool IsAnswerable => State == AiAgentRequestState.Open && Request.Kind != AiAgentRequestKind.Unknown;
}

public sealed record AiAgentAccountEntry(
	string Ref,
	string IntegrationId,
	LocalizedText ProviderName,
	AiAgentUsageAccount Account,
	IReadOnlyList<AiAgentLimitEntry> Limits,
	bool IsStale)
{
	public bool IsCurrent => !IsStale && Account.Availability == AiAgentUsageAvailability.Available;
}

public sealed record AiAgentLimitEntry(string Ref, AiAgentUsageLimit Limit, string? SessionRef = null);

public sealed record AiAgentSnapshot(
	IReadOnlyList<AiAgentProviderEntry> Providers,
	IReadOnlyList<AiAgentSessionEntry> Sessions,
	IReadOnlyList<AiAgentRequestEntry> Requests,
	IReadOnlyList<AiAgentAccountEntry> Accounts)
{
	public static readonly AiAgentSnapshot Empty = new([], [], [], []);

	private const string ScopeSeparator = " · ";

	public AiAgentSessionStatus StatusOf(AiAgentSessionEntry session)
	{
		return Requests.Any(request => request.SessionRef == session.Ref)
			? AiAgentSessionStatus.WaitingForUser
			: session.Session.Status;
	}

	public bool IsCurrent(AiAgentSessionEntry session)
	{
		return !session.IsStale && ProviderOf(session.Ref)?.Requests != AiAgentSectionState.Failed;
	}

	public AiAgentProviderEntry? ProviderOf(string? reference)
	{
		return reference is null
			? null
			: Providers.FirstOrDefault(provider
				=> reference.StartsWith(provider.IntegrationId + QualifiedId.Separator, StringComparison.Ordinal));
	}

	public string ScopeOf(AiAgentLimitEntry limit)
	{
		return Join(limit.Limit.Model, FindSession(limit.SessionRef)?.Session.Title);
	}

	public static string Join(params IEnumerable<string?> parts)
	{
		return string.Join(ScopeSeparator, parts.Where(part => !string.IsNullOrEmpty(part)));
	}

	public AiAgentSessionEntry? FindSession(string? sessionRef)
	{
		return Sessions.FirstOrDefault(entry => string.Equals(entry.Ref, sessionRef, StringComparison.Ordinal));
	}

	public AiAgentRequestEntry? FindRequest(string? requestRef)
	{
		return Requests.FirstOrDefault(entry => string.Equals(entry.Ref, requestRef, StringComparison.Ordinal));
	}

	public (AiAgentAccountEntry Account, AiAgentLimitEntry Limit)? FindLimit(string? limitRef)
	{
		foreach (var account in Accounts)
		{
			if (account.Limits.FirstOrDefault(entry
					=> string.Equals(entry.Ref, limitRef, StringComparison.Ordinal)) is { } limit)
			{
				return (account, limit);
			}
		}

		return null;
	}
}
