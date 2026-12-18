using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeck.Plugin.Hosting.Capabilities.AiAgents;

internal static class AiAgentDescriptorMapper
{
	private const int ResultFramingBytes = 64;

	public static AiAgentSessionsResult ToSessionsResult(
		IReadOnlyList<(AiAgentSession Session, bool Controllable)> sessions)
	{
		var ordered = sessions
			.OrderByDescending(entry => entry.Session.LastActivityAt ?? entry.Session.StartedAt)
			.Select(entry => ToDto(entry.Session, entry.Controllable));
		var kept = Fit(ordered, ProtocolLimits.MaxAiAgentSessions);
		return new AiAgentSessionsResult { Sessions = kept, Truncated = kept.Count < sessions.Count };
	}

	public static AiAgentRequestsResult ToRequestsResult(IReadOnlyList<AiAgentRequest> requests)
	{
		var ordered = requests.OrderBy(request => request.CreatedAt ?? DateTimeOffset.MinValue).Select(ToDto);
		var kept = Fit(ordered, ProtocolLimits.MaxAiAgentRequests);
		return new AiAgentRequestsResult { Requests = kept, Truncated = kept.Count < requests.Count };
	}

	public static AiAgentUsageResult ToUsageResult(IReadOnlyList<AiAgentUsageAccount> accounts)
	{
		var kept = Fit(accounts.Select(ToDto), ProtocolLimits.MaxAiAgentUsageAccounts);
		return new AiAgentUsageResult
		{
			Accounts = kept,
			Truncated = kept.Count < accounts.Count
				|| accounts.Any(account => account.Limits.Count > ProtocolLimits.MaxAiAgentUsageLimits)
		};
	}

	public static AiAgentCommandResultDto ToDto(AiAgentCommandResult result)
	{
		return new AiAgentCommandResultDto
		{
			Status = NameOf(result.Status, AiAgentCommandStatus.Unknown),
			Message = Clip(result.Message, ProtocolLimits.MaxAiAgentTextLength)
		};
	}

	private static AiAgentSessionDto ToDto(AiAgentSession session, bool controllable)
	{
		return new AiAgentSessionDto
		{
			Id = session.Id,
			Title = Clip(session.Title, ProtocolLimits.MaxAiAgentNameLength) ?? string.Empty,
			Description = Clip(session.Description, ProtocolLimits.MaxAiAgentTextLength),
			AgentName = Clip(session.AgentName, ProtocolLimits.MaxAiAgentNameLength),
			Icon = session.Icon is { } icon
				&& icon.Type.Length <= ProtocolLimits.MaxAiAgentNameLength
				&& icon.Reference.Length <= ProtocolLimits.MaxAiAgentNameLength
					? new AiAgentIconDto { Type = icon.Type, Reference = icon.Reference }
					: null,
			AccentColor = Clip(session.AccentColor, ProtocolLimits.MaxAiAgentNameLength),
			Model = Clip(session.Model, ProtocolLimits.MaxAiAgentNameLength),
			Kind = Clip(session.Kind, ProtocolLimits.MaxAiAgentNameLength),
			Project = Clip(session.Project, ProtocolLimits.MaxAiAgentNameLength),
			WorkingDirectory = Clip(session.WorkingDirectory, ProtocolLimits.MaxAiAgentTextLength),
			Status = NameOf(session.Status, AiAgentSessionStatus.Unknown),
			Activity = Clip(session.Activity, ProtocolLimits.MaxAiAgentTextLength),
			StartedAt = session.StartedAt,
			LastActivityAt = session.LastActivityAt,
			AccountId = session.AccountId,
			AcceptsPrompts = controllable && session.AcceptsPrompts,
			SupportedControls = controllable && session.SupportedControls.Count > 0
				? [.. session.SupportedControls.Where(Enum.IsDefined).Distinct().Select(control => control.ToString())]
				: null
		};
	}

	private static AiAgentRequestDto ToDto(AiAgentRequest request)
	{
		var options = request.Options.Take(ProtocolLimits.MaxAiAgentRequestOptions).Select(ToDto).ToList();
		var dto = new AiAgentRequestDto
		{
			Id = request.Id,
			SessionId = request.SessionId,
			Kind = NameOf(request.Kind, AiAgentRequestKind.Unknown),
			Title = Clip((LocalizedText?)request.Title, ProtocolLimits.MaxAiAgentNameLength)!.Value,
			Message = Clip(request.Message, ProtocolLimits.MaxAiAgentRequestMessageLength),
			Options = options.Count == 0 ? null : options,
			MinSelections = request.MinSelections,
			MaxSelections = request.MaxSelections,
			Placeholder = Clip(request.Placeholder, ProtocolLimits.MaxAiAgentNameLength),
			CreatedAt = request.CreatedAt,
			ExpiresAt = request.ExpiresAt,
			IsDismissible = request.IsDismissible
		};

		return dto with
		{
			IsTruncated = request.IsTruncated
			|| dto.Title != request.Title
			|| dto.Message != request.Message
			|| options.Count < request.Options.Count
			|| options.Zip(request.Options)
				.Any(pair => pair.First.Label != pair.Second.Label
					|| pair.First.Description != pair.Second.Description)
		};
	}

	private static AiAgentRequestOptionDto ToDto(AiAgentRequestOption option)
	{
		return new AiAgentRequestOptionDto
		{
			Id = option.Id,
			Label = Clip((LocalizedText?)option.Label, ProtocolLimits.MaxAiAgentNameLength)!.Value,
			Description = Clip(option.Description, ProtocolLimits.MaxAiAgentTextLength),
			Style = option.Style == AiAgentOptionStyle.Default
				? null
				: NameOf(option.Style, AiAgentOptionStyle.Default)
		};
	}

	private static AiAgentUsageAccountDto ToDto(AiAgentUsageAccount account)
	{
		return new AiAgentUsageAccountDto
		{
			Id = account.Id,
			Name = Clip(account.Name, ProtocolLimits.MaxAiAgentNameLength) ?? string.Empty,
			Plan = Clip(account.Plan, ProtocolLimits.MaxAiAgentNameLength),
			Availability = NameOf(account.Availability, AiAgentUsageAvailability.Unknown),
			StatusMessage = Clip(account.StatusMessage, ProtocolLimits.MaxAiAgentTextLength),
			UpdatedAt = account.UpdatedAt,
			Limits = [.. account.Limits.Take(ProtocolLimits.MaxAiAgentUsageLimits).Select(ToDto)]
		};
	}

	private static AiAgentUsageLimitDto ToDto(AiAgentUsageLimit limit)
	{
		return new AiAgentUsageLimitDto
		{
			Id = limit.Id,
			Name = Clip((LocalizedText?)limit.Name, ProtocolLimits.MaxAiAgentNameLength)!.Value,
			Kind = Clip(limit.Kind, ProtocolLimits.MaxAiAgentNameLength),
			Unit = Clip(limit.Unit, ProtocolLimits.MaxAiAgentNameLength),
			Currency = Clip(limit.Currency, ProtocolLimits.MaxAiAgentNameLength),
			Used = limit.Used,
			Limit = limit.Limit,
			Remaining = limit.Remaining,
			UsedPercent = limit.UsedPercent is { } percent && double.IsFinite(percent) ? percent : null,
			WindowSeconds = limit.Window is { } window ? (long)window.TotalSeconds : null,
			ResetsAt = limit.ResetsAt,
			Model = Clip(limit.Model, ProtocolLimits.MaxAiAgentNameLength),
			SessionId = limit.SessionId
		};
	}

	private static List<T> Fit<T>(IEnumerable<T> items, int maxCount)
	{
		var kept = new List<T>();
		var used = ResultFramingBytes;

		foreach (var item in items.Take(maxCount))
		{
			used += JsonSerializer.SerializeToUtf8Bytes(item, PluginProtocolJson.Options).Length + 1;

			if (used > ProtocolLimits.MaxAiAgentReplyBytes)
			{
				break;
			}

			kept.Add(item);
		}

		return kept;
	}

	private static string NameOf<TEnum>(TEnum value, TEnum fallback)
		where TEnum : struct, Enum
	{
		return (Enum.IsDefined(value) ? value : fallback).ToString();
	}

	private static LocalizedText? Clip(LocalizedText? text, int maxLength)
	{
		return text is { Literal: { } literal } ? LocalizedText.FromLiteral(Clip(literal, maxLength)) : text;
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
