using System.Text.Json;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Widgets.Configuration;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed record AiAgentOverviewSettings(
	IReadOnlyList<string> Providers,
	bool ShowFinished,
	bool AllowAnswers,
	string? BackgroundColor,
	IReadOnlyList<string> Agents,
	string? AccentColor)
{
	public static AiAgentOverviewSettings Parse(JsonElement data)
	{
		return new AiAgentOverviewSettings(AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.ProvidersKey),
			WidgetConfigJson.ReadBool(data, AiAgentWidgetTypes.ShowFinishedKey) ?? false,
			AiAgentWidgetCommandPolicy.Allows(data),
			AiAgentWidgetData.ReadBackground(data),
			AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.AgentsKey),
			AiAgentWidgetData.ReadAccent(data));
	}
}

internal sealed record AiAgentSessionSettings(
	bool IsChosen,
	string Session,
	IReadOnlyList<string> Providers,
	IReadOnlyList<string> Kinds,
	IReadOnlyList<string> Statuses,
	string Project,
	bool AllowAnswers,
	string? BackgroundColor,
	IReadOnlyList<string> Agents,
	string? AccentColor)
{
	public static AiAgentSessionSettings Parse(JsonElement data)
	{
		return new AiAgentSessionSettings(WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.SessionModeKey)
			== AiAgentWidgetTypes.SessionModeChosen,
			WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.SessionKey) ?? string.Empty,
			AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.ProvidersKey),
			AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.KindsKey),
			AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.StatusesKey),
			WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.ProjectKey)?.Trim() ?? string.Empty,
			AiAgentWidgetCommandPolicy.Allows(data),
			AiAgentWidgetData.ReadBackground(data),
			AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.AgentsKey),
			AiAgentWidgetData.ReadAccent(data));
	}
}

internal sealed record AiAgentUsageSettings(
	IReadOnlyList<string> Accounts,
	bool ShowsRemaining,
	string? BackgroundColor,
	string? AccentColor)
{
	public static AiAgentUsageSettings Parse(JsonElement data)
	{
		return new AiAgentUsageSettings(AiAgentWidgetData.ReadList(data, AiAgentWidgetTypes.AccountsKey),
			AiAgentWidgetData.ShowsRemaining(data),
			AiAgentWidgetData.ReadBackground(data),
			AiAgentWidgetData.ReadAccent(data));
	}
}

internal sealed record AiAgentUsageLimitSettings(
	string Limit,
	bool IsBar,
	bool ShowsRemaining,
	string? BackgroundColor,
	string? AccentColor)
{
	public static AiAgentUsageLimitSettings Parse(JsonElement data)
	{
		return new AiAgentUsageLimitSettings(
			WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.LimitKey) ?? string.Empty,
			WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.StyleKey) == AiAgentWidgetTypes.StyleBar,
			AiAgentWidgetData.ShowsRemaining(data),
			AiAgentWidgetData.ReadBackground(data),
			AiAgentWidgetData.ReadAccent(data));
	}
}

internal static class AiAgentWidgetData
{
	public static bool ShowsRemaining(JsonElement data)
	{
		return WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.ValueKey) == AiAgentWidgetTypes.ValueRemaining;
	}

	public static string? ReadBackground(JsonElement data)
	{
		return WidgetColor.NormalizeBackground(WidgetConfigJson.ReadString(data, "backgroundColor"));
	}

	public static string? ReadAccent(JsonElement data)
	{
		return WidgetColor.Normalize(WidgetConfigJson.ReadString(data, AiAgentWidgetTypes.AccentColorKey));
	}

	public static IReadOnlyList<string> ReadList(JsonElement data, string key)
	{
		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(key, out var items)
			|| items.ValueKind != JsonValueKind.Array)
		{
			return [];
		}

		return
		[
			.. items.EnumerateArray()
				.Where(item => item.ValueKind == JsonValueKind.String)
				.Select(item => item.GetString()!)
				.Where(item => item.Length > 0)
				.Distinct(StringComparer.Ordinal)
		];
	}
}
