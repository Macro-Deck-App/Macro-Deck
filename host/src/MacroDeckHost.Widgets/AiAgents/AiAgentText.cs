using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Calendar;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentText
{
	public const string AccentColor = "#0a84ff";

	public const string AttentionColor = WidgetThresholds.Orange;

	private const string DoneColor = WidgetThresholds.Green;

	private const string FailedColor = WidgetThresholds.Red;

	public const string NeutralColor = "#8e8e93";

	private const double HighUsePercent = 75;

	private const double CriticalUsePercent = 90;

	public static LocalizedText Status(AiAgentSessionStatus status)
	{
		return status switch
		{
			AiAgentSessionStatus.Idle => Strings.Status.Idle(),
			AiAgentSessionStatus.Running => Strings.Status.Running(),
			AiAgentSessionStatus.WaitingForUser => Strings.Status.WaitingForUser(),
			AiAgentSessionStatus.Paused => Strings.Status.Paused(),
			AiAgentSessionStatus.Completed => Strings.Status.Completed(),
			AiAgentSessionStatus.Failed => Strings.Status.Failed(),
			AiAgentSessionStatus.Stopped => Strings.Status.Stopped(),
			_ => Strings.Status.Unknown()
		};
	}

	public static string Accent(
		AiAgentSnapshot snapshot,
		string integrationId,
		string? sessionColor,
		string? widgetColor)
	{
		return WidgetColor.Normalize(widgetColor)
			?? WidgetColor.Normalize(sessionColor)
			?? WidgetColor.Normalize(snapshot.Providers
				.FirstOrDefault(provider => provider.IntegrationId == integrationId)
				?.AccentColor)
			?? AccentColor;
	}

	public static string StatusColor(AiAgentSessionStatus status, string accent = AccentColor)
	{
		return status switch
		{
			AiAgentSessionStatus.Running => accent,
			AiAgentSessionStatus.WaitingForUser => AttentionColor,
			AiAgentSessionStatus.Completed => DoneColor,
			AiAgentSessionStatus.Failed => FailedColor,
			_ => NeutralColor
		};
	}

	public static string KindOf(string? kind)
	{
		return kind is AiAgentSessionKinds.Chat
			or AiAgentSessionKinds.Coding
			or AiAgentSessionKinds.Autonomous
			or AiAgentSessionKinds.BackgroundTask
			? kind
			: AiAgentWidgetTypes.OtherKind;
	}

	public static LocalizedText Kind(string? kind)
	{
		return kind switch
		{
			AiAgentSessionKinds.Chat => Strings.Kind.Chat(),
			AiAgentSessionKinds.Coding => Strings.Kind.Coding(),
			AiAgentSessionKinds.Autonomous => Strings.Kind.Autonomous(),
			AiAgentSessionKinds.BackgroundTask => Strings.Kind.BackgroundTask(),
			_ => Strings.Kind.Other()
		};
	}

	public static LocalizedText Outcome(AiAgentCommandReport report, LocalizedText accepted)
	{
		if (!report.Message.IsEmpty)
		{
			return report.Message;
		}

		return report.Outcome switch
		{
			AiAgentCommandOutcome.Accepted => accepted,
			AiAgentCommandOutcome.NoLongerPending => Strings.Result.NoEffect(),
			AiAgentCommandOutcome.Rejected => Strings.Result.Rejected(),
			AiAgentCommandOutcome.Unconfirmed => Strings.Result.Unconfirmed(),
			AiAgentCommandOutcome.Invalid => Strings.Result.Invalid(),
			AiAgentCommandOutcome.InProgress => Strings.Result.InProgress(),
			AiAgentCommandOutcome.HostLocked => Localization.AppStrings.Errors.Common.HostLocked(),
			AiAgentCommandOutcome.TurnedOff => Strings.Dialog.ViewOnly(),
			_ => Strings.Result.Unavailable()
		};
	}

	public static LocalizedText ResetsIn(DateTimeOffset? resetsAt, DateTimeOffset now)
	{
		return resetsAt > now ? Strings.ResetsIn(CalendarCountdown.Countdown(resetsAt.Value - now)) : default;
	}

	public static LocalizedText ExpiresIn(DateTimeOffset? expiresAt, DateTimeOffset now)
	{
		return expiresAt > now ? Strings.ExpiresIn(CalendarCountdown.Countdown(expiresAt.Value - now)) : default;
	}

	public static string UseColor(double usedPercent, string accent = AccentColor)
	{
		return usedPercent >= CriticalUsePercent ? FailedColor
			: usedPercent >= HighUsePercent ? AttentionColor
			: accent;
	}

	public static LocalizedText Amount(AiAgentUsageLimit limit, bool remaining, CultureInfo culture)
	{
		var number = Number(limit, remaining, culture);
		var unit = Unit(limit);

		return number.IsEmpty || unit.IsEmpty ? number : Strings.Amount.WithUnit(number, unit);
	}

	public static LocalizedText Number(AiAgentUsageLimit limit, bool remaining, CultureInfo culture)
	{
		var amount = remaining ? AiAgentUsageMath.Remaining(limit) : AiAgentUsageMath.Used(limit);

		if (amount is null)
		{
			return default;
		}

		return AiAgentUsageMath.Total(limit) is { } total
			? Strings.Amount.Of(Number(amount.Value, limit, culture), Number(total, limit, culture))
			: Number(amount.Value, limit, culture);
	}

	public static LocalizedText Unit(AiAgentUsageLimit limit)
	{
		return limit.Unit switch
		{
			null or "" or AiAgentUsageUnits.Currency => default,
			AiAgentUsageUnits.Tokens => Strings.Unit.Tokens(),
			AiAgentUsageUnits.Requests => Strings.Unit.Requests(),
			AiAgentUsageUnits.Messages => Strings.Unit.Messages(),
			AiAgentUsageUnits.Credits => Strings.Unit.Credits(),
			_ => limit.Unit
		};
	}

	private static LocalizedText Number(decimal value, AiAgentUsageLimit limit, CultureInfo culture)
	{
		if (limit.Unit == AiAgentUsageUnits.Currency)
		{
			var amount = value.ToString("N2", culture);
			return string.IsNullOrEmpty(limit.Currency) ? amount : $"{amount} {limit.Currency}";
		}

		return Math.Abs(value) switch
		{
			>= 1_000_000_000 => Strings.Amount.Billion((value / 1_000_000_000).ToString("0.#", culture)),
			>= 1_000_000 => Strings.Amount.Million((value / 1_000_000).ToString("0.#", culture)),
			>= 10_000 => Strings.Amount.Thousand((value / 1_000).ToString("0.#", culture)),
			_ => value.ToString("#,0.##", culture)
		};
	}
}
