using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Identity;
using MacroDeckHost.Application.Plugins.IconPacks;

namespace MacroDeckHost.Application.AiAgents;

internal static class AiAgentNormalizer
{
	private const int Name = ProtocolLimits.MaxAiAgentNameLength;

	private const int Text = ProtocolLimits.MaxAiAgentTextLength;

	public static IReadOnlyList<AiAgentSession> Sessions(
		IEnumerable<AiAgentSession>? sessions,
		bool controllable)
	{
		return
		[
			.. Valid(sessions, session => session.Id)
				.OrderByDescending(session => session.LastActivityAt ?? session.StartedAt)
				.Take(ProtocolLimits.MaxAiAgentSessions)
				.Select(session => session with
				{
					Title = Clip(session.Title, Name) ?? string.Empty,
					Description = Clip(session.Description, Text),
					AgentName = Clip(session.AgentName, Name),
					Icon = Icon(session.Icon),
					AccentColor = Color(session.AccentColor),
					Model = Clip(session.Model, Name),
					Kind = Clip(session.Kind, Name),
					Project = Clip(session.Project, Name),
					WorkingDirectory = Clip(session.WorkingDirectory, Text),
					Status = Enum.IsDefined(session.Status) ? session.Status : AiAgentSessionStatus.Unknown,
					Activity = Clip(session.Activity, Text),
					AcceptsPrompts = controllable && session.AcceptsPrompts,
					SupportedControls = controllable
						? [.. session.SupportedControls.Where(Enum.IsDefined).Distinct()]
						: []
				})
		];
	}

	public static AiAgentRequestPage Requests(AiAgentRequestPage page)
	{
		var valid = Valid(page.Requests, request => request.Id).ToList();
		return new AiAgentRequestPage([
				.. valid.OrderBy(request => request.CreatedAt ?? DateTimeOffset.MinValue)
					.Take(ProtocolLimits.MaxAiAgentRequests)
					.Select(Request)
			],
			page.Truncated || valid.Count > ProtocolLimits.MaxAiAgentRequests);
	}

	public static IReadOnlyList<AiAgentUsageAccount> Accounts(IEnumerable<AiAgentUsageAccount>? accounts)
	{
		return
		[
			.. Valid(accounts, account => account.Id)
				.Take(ProtocolLimits.MaxAiAgentUsageAccounts)
				.Select(account => account with
				{
					Name = Clip(account.Name, Name) ?? string.Empty,
					Plan = Clip(account.Plan, Name),
					Availability = Enum.IsDefined(account.Availability)
						? account.Availability
						: AiAgentUsageAvailability.Unknown,
					StatusMessage = Clip(account.StatusMessage, Text),
					Limits =
					[
						.. Valid(account.Limits, limit => limit.Id)
							.Take(ProtocolLimits.MaxAiAgentUsageLimits)
							.Select(Limit)
					]
				})
		];
	}

	private static AiAgentRequest Request(AiAgentRequest request)
	{
		var pairs = Valid(request.Options, option => option.Id)
			.Take(ProtocolLimits.MaxAiAgentRequestOptions)
			.Select(option => (Original: option, Normalized: option with
			{
				Label = Clip(option.Label, Name),
				Description = Clip(option.Description, Text),
				Style = Enum.IsDefined(option.Style) ? option.Style : AiAgentOptionStyle.Default
			}))
			.ToList();
		var options = pairs.Select(pair => pair.Normalized).ToList();
		var normalized = request with
		{
			Kind = KindOf(request, options.Count),
			Title = Clip(request.Title, Name),
			Message = Clip(request.Message, ProtocolLimits.MaxAiAgentRequestMessageLength),
			Options = options,
			Placeholder = Clip(request.Placeholder, Name)
		};

		return normalized with
		{
			IsTruncated = request.IsTruncated
			|| WasCut(request.Title, normalized.Title)
			|| WasCut(request.Message, normalized.Message)
			|| options.Count < (request.Options?.Count ?? 0)
			|| pairs.Any(pair => WasCut(pair.Original.Label, pair.Normalized.Label)
				|| WasCut(pair.Original.Description, pair.Normalized.Description))
		};
	}

	private static bool WasCut(LocalizedText? original, LocalizedText? normalized)
	{
		return original is { IsEmpty: false } && normalized != original;
	}

	// Options replace approve and deny, so a request that lost all of its own must not fall back to them.
	private static AiAgentRequestKind KindOf(AiAgentRequest request, int optionCount)
	{
		var needsOptions = request.Kind is AiAgentRequestKind.SingleChoice or AiAgentRequestKind.MultipleChoice
			|| request.Kind is AiAgentRequestKind.Approval or AiAgentRequestKind.Confirmation
			&& request.Options.Count > 0;

		return !Enum.IsDefined(request.Kind) || needsOptions && optionCount == 0
			? AiAgentRequestKind.Unknown
			: request.Kind;
	}

	public static string? Color(string? value)
	{
		return value is { Length: > 0 and <= Name } ? value : null;
	}

	private static AiAgentIcon? Icon(AiAgentIcon? icon)
	{
		return icon is { Type: AiAgentIcon.PluginIconType }
			&& PluginIconReferences.TryParse(icon.Reference, out _, out _)
				? icon
				: null;
	}

	private static AiAgentUsageLimit Limit(AiAgentUsageLimit limit)
	{
		return limit with
		{
			Name = Clip(limit.Name, Name),
			Kind = Clip(limit.Kind, Name),
			Unit = Clip(limit.Unit, Name),
			Currency = Clip(limit.Currency, Name),
			Model = Clip(limit.Model, Name),
			UsedPercent = limit.UsedPercent is { } percent && double.IsFinite(percent) ? percent : null
		};
	}

	private static IEnumerable<T> Valid<T>(IEnumerable<T>? items, Func<T, string> id)
		where T : class
	{
		return (items ?? [])
			.Where(item => item is not null && MacroDeckId.IsValidLocalId(id(item), LocalIdKind.Resource))
			.DistinctBy(id, StringComparer.Ordinal);
	}

	private static LocalizedText Clip(LocalizedText text, int maxLength)
	{
		return text.Literal is { } literal ? LocalizedText.FromLiteral(Clip(literal, maxLength)) : text;
	}

	private static LocalizedText? Clip(LocalizedText? text, int maxLength)
	{
		return text is { IsEmpty: false } value ? Clip(value, maxLength) : (LocalizedText?)null;
	}

	private static string? Clip(string? text, int maxLength)
	{
		if (text is null || text.Length <= maxLength)
		{
			return text;
		}

		var length = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
		return text[..length];
	}
}
