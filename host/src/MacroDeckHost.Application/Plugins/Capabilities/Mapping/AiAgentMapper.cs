using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeckHost.Application.Plugins.Capabilities.Mapping;

internal static class AiAgentMapper
{
	public static AiAgentSession ToDomain(AiAgentSessionDto dto)
	{
		return new AiAgentSession
		{
			Id = dto.Id,
			Title = dto.Title,
			Description = dto.Description,
			AgentName = dto.AgentName,
			Icon = dto.Icon is { } icon ? new AiAgentIcon(icon.Type, icon.Reference) : null,
			AccentColor = dto.AccentColor,
			Model = dto.Model,
			Kind = dto.Kind,
			Project = dto.Project,
			WorkingDirectory = dto.WorkingDirectory,
			Status = Parse(dto.Status, AiAgentSessionStatus.Unknown),
			Activity = dto.Activity,
			StartedAt = dto.StartedAt,
			LastActivityAt = dto.LastActivityAt,
			AccountId = dto.AccountId,
			AcceptsPrompts = dto.AcceptsPrompts,
			SupportedControls =
			[
				.. (dto.SupportedControls ?? [])
				.Select(name => ParseOrNull<AiAgentSessionControl>(name))
				.OfType<AiAgentSessionControl>()
			]
		};
	}

	public static AiAgentRequest ToDomain(AiAgentRequestDto dto)
	{
		return new AiAgentRequest
		{
			Id = dto.Id,
			SessionId = dto.SessionId,
			Kind = Parse(dto.Kind, AiAgentRequestKind.Unknown),
			Title = dto.Title,
			Message = dto.Message,
			Options =
			[
				.. (dto.Options ?? []).Select(option => new AiAgentRequestOption
				{
					Id = option.Id,
					Label = option.Label,
					Description = option.Description,
					Style = Parse(option.Style, AiAgentOptionStyle.Default)
				})
			],
			MinSelections = dto.MinSelections,
			MaxSelections = dto.MaxSelections,
			Placeholder = dto.Placeholder,
			CreatedAt = dto.CreatedAt,
			ExpiresAt = dto.ExpiresAt,
			IsDismissible = dto.IsDismissible,
			IsTruncated = dto.IsTruncated
		};
	}

	public static AiAgentUsageAccount ToDomain(AiAgentUsageAccountDto dto)
	{
		return new AiAgentUsageAccount
		{
			Id = dto.Id,
			Name = dto.Name,
			Plan = dto.Plan,
			Availability = Parse(dto.Availability, AiAgentUsageAvailability.Unknown),
			StatusMessage = dto.StatusMessage,
			UpdatedAt = dto.UpdatedAt,
			Limits = [.. dto.Limits.Select(ToDomain)]
		};
	}

	public static AiAgentCommandResult ToDomain(AiAgentCommandResultDto dto)
	{
		return new AiAgentCommandResult(Parse(dto.Status, AiAgentCommandStatus.Unknown), dto.Message);
	}

	private static AiAgentUsageLimit ToDomain(AiAgentUsageLimitDto dto)
	{
		return new AiAgentUsageLimit
		{
			Id = dto.Id,
			Name = dto.Name,
			Kind = dto.Kind,
			Unit = dto.Unit,
			Currency = dto.Currency,
			Used = dto.Used,
			Limit = dto.Limit,
			Remaining = dto.Remaining,
			UsedPercent = dto.UsedPercent,
			Window = dto.WindowSeconds is > 0 and <= int.MaxValue
				? TimeSpan.FromSeconds(dto.WindowSeconds.Value)
				: null,
			ResetsAt = dto.ResetsAt,
			Model = dto.Model,
			SessionId = dto.SessionId
		};
	}

	private static TEnum Parse<TEnum>(string? name, TEnum fallback)
		where TEnum : struct, Enum
	{
		return ParseOrNull<TEnum>(name) ?? fallback;
	}

	// Matched by name rather than through Enum.TryParse, which also accepts "3" and a comma list.
	private static TEnum? ParseOrNull<TEnum>(string? name)
		where TEnum : struct, Enum
	{
		foreach (var value in Enum.GetValues<TEnum>())
		{
			if (string.Equals(value.ToString(), name, StringComparison.Ordinal))
			{
				return value;
			}
		}

		return null;
	}
}
