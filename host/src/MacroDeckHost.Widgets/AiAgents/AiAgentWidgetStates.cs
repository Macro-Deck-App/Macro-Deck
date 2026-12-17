using System.Security.Cryptography;
using System.Text;
using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Ui.Model.Resources;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Widgets.EmailInbox;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed record AiAgentRow(
	string Key,
	string? SessionRef,
	string? RequestRef,
	LocalizedText Title,
	LocalizedText Detail,
	string Color,
	int Requests,
	EmailInboxTime Time,
	bool IsStale,
	UiResource? Icon = null);

internal sealed record AiAgentOverviewState(
	IReadOnlyList<AiAgentRow> Rows,
	int Requests,
	bool HasMoreRequests,
	bool IsStale,
	LocalizedText Notice);

internal sealed record AiAgentSessionState(
	AiAgentRow? Row,
	LocalizedText Status,
	LocalizedText Detail,
	LocalizedText Source,
	int Index,
	int Count,
	LocalizedText Notice);

internal sealed record AiAgentLimitRow(
	string Key,
	LocalizedText Name,
	string Scope,
	string Source,
	LocalizedText Percent,
	LocalizedText ShortPercent,
	LocalizedText Amount,
	LocalizedText Number,
	LocalizedText Unit,
	LocalizedText Resets,
	LocalizedText Updated,
	double? Level,
	string Color,
	LocalizedText Caption,
	bool IsStale);

internal sealed record AiAgentUsageState(IReadOnlyList<AiAgentLimitRow> Rows, bool IsStale, LocalizedText Notice);

internal sealed record AiAgentUsageLimitState(AiAgentLimitRow? Row, LocalizedText Notice);

internal static class AiAgentWidgetStates
{
	public const int MaxRows = 6;

	public static AiAgentOverviewState Overview(
		AiAgentSnapshot snapshot,
		DateTimeOffset now,
		AiAgentOverviewSettings settings,
		AiAgentFormat format,
		AiAgentIcons? icons = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var requests = snapshot.Requests
			.Where(request => Matches(settings.Providers, request.IntegrationId))
			.Where(request => settings.Agents.Count == 0
				|| snapshot.FindSession(request.SessionRef) is { } owner && IsAgent(settings.Agents, owner))
			.ToList();
		var sessions = snapshot.Sessions
			.Where(session => Matches(settings.Providers, session.IntegrationId))
			.Where(session => IsAgent(settings.Agents, session))
			.Where(session => settings.ShowFinished
				|| !IsFinished(session.Session.Status)
				|| requests.Exists(request => request.SessionRef == session.Ref))
			.ToList();
		var detached = requests
			.Where(request => sessions.TrueForAll(session => session.Ref != request.SessionRef))
			.Select(request => RequestRow(snapshot, request, now, format, icons));
		var rows = detached
			.Concat(sessions.OrderBy(session => Urgency(session, requests))
				.ThenByDescending(LastActivity)
				.Select(session => SessionRow(snapshot, session, requests, now, format, icons, settings.AccentColor)))
			.Take(MaxRows)
			.ToList();
		var providers = snapshot.Providers
			.Where(provider => Matches(settings.Providers, provider.IntegrationId))
			.Where(provider => provider.HasSessions || provider.HasInteractions)
			.ToList();

		return new AiAgentOverviewState(rows,
			requests.Count,
			providers.Exists(provider => provider.HasMoreRequests),
			sessions.Exists(session => session.IsStale),
			rows.Count > 0
				? default
				: Empty([.. providers.SelectMany(provider => new[] { provider.Sessions, provider.Requests })],
					Strings.NoSessions()));
	}

	public static AiAgentSessionState Session(
		AiAgentSnapshot snapshot,
		DateTimeOffset now,
		AiAgentSessionSettings settings,
		AiAgentFormat format,
		string? shownRef,
		AiAgentIcons? icons = null)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var matches = Sessions(snapshot, settings);
		var index = Math.Max(0, matches.FindIndex(session => session.Ref == shownRef));

		if (matches.Count == 0)
		{
			var providers = snapshot.Providers
				.Where(provider => provider.HasSessions)
				.Where(provider => settings.IsChosen || Matches(settings.Providers, provider.IntegrationId))
				.ToList();

			return new AiAgentSessionState(null,
				default,
				default,
				default,
				0,
				0,
				Empty([.. providers.Select(provider => provider.Sessions)],
					settings.IsChosen ? Strings.Dialog.SessionGone() : Strings.NoMatch()));
		}

		var session = matches[index];
		var requests = snapshot.Requests.Where(request => request.SessionRef == session.Ref).ToList();
		var showsActivity = requests.Count > 0
			|| !snapshot.IsCurrent(session)
			|| session.Session.Activity is { IsEmpty: false };
		var row = SessionRow(snapshot, session, requests, now, format, icons, settings.AccentColor);

		return new AiAgentSessionState(row,
			AiAgentText.Status(snapshot.StatusOf(session)),
			showsActivity ? row.Detail : default,
			Source(session),
			index,
			matches.Count,
			default);
	}

	public static List<AiAgentSessionEntry> Sessions(AiAgentSnapshot snapshot, AiAgentSessionSettings settings)
	{
		if (settings.IsChosen)
		{
			return snapshot.FindSession(settings.Session) is { } chosen ? [chosen] : [];
		}

		return
		[
			.. snapshot.Sessions
				.Where(session => Matches(settings.Providers, session.IntegrationId))
				.Where(session => IsAgent(settings.Agents, session))
				.Where(session => Matches(settings.Kinds, AiAgentText.KindOf(session.Session.Kind)))
				.Where(session => Matches(settings.Statuses, snapshot.StatusOf(session).ToString()))
				.Where(session => settings.Project.Length == 0
					|| session.Session.Project?.Contains(settings.Project, StringComparison.OrdinalIgnoreCase) == true)
				.OrderBy(session => Urgency(session, snapshot.Requests))
				.ThenByDescending(LastActivity)
		];
	}

	public static AiAgentUsageState Usage(
		AiAgentSnapshot snapshot,
		DateTimeOffset now,
		AiAgentUsageSettings settings,
		AiAgentFormat format)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var accounts = snapshot.Accounts.Where(account => Matches(settings.Accounts, account.Ref)).ToList();
		var showsAccount = accounts.Count > 1;
		var rows = accounts
			.SelectMany(account => account.Limits.Select(limit
				=> LimitRow(snapshot,
					account,
					limit,
					now,
					settings.ShowsRemaining,
					showsAccount,
					format,
					settings.AccentColor)))
			.Take(MaxRows)
			.ToList();

		return new AiAgentUsageState(rows,
			accounts.Exists(account => !account.IsCurrent),
			rows.Count > 0 ? default : NoUsage(snapshot, accounts));
	}

	public static AiAgentUsageLimitState UsageLimit(
		AiAgentSnapshot snapshot,
		DateTimeOffset now,
		AiAgentUsageLimitSettings settings,
		AiAgentFormat format)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var limitRef = settings.Limit.Length > 0
			? settings.Limit
			: snapshot.Accounts.SelectMany(account => account.Limits).FirstOrDefault()?.Ref;

		if (snapshot.FindLimit(limitRef) is not { } found)
		{
			return new AiAgentUsageLimitState(null,
				settings.Limit.Length > 0 && snapshot.Accounts.Count > 0
					? Strings.LimitUnavailable()
					: NoUsage(snapshot, snapshot.Accounts));
		}

		return new AiAgentUsageLimitState(LimitRow(snapshot,
				found.Account,
				found.Limit,
				now,
				settings.ShowsRemaining,
				snapshot.Accounts.Count > 1,
				format,
				settings.AccentColor),
			default);
	}

	public static string KeyOf(string reference)
	{
		return "a" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference)))[..16];
	}

	public static AiAgentRequestEntry? Next(IEnumerable<AiAgentRequestEntry> requests)
	{
		return requests.OrderBy(request => request.IsAnswerable ? 0 : 1).FirstOrDefault();
	}

	private static AiAgentRow SessionRow(
		AiAgentSnapshot snapshot,
		AiAgentSessionEntry entry,
		List<AiAgentRequestEntry> requests,
		DateTimeOffset now,
		AiAgentFormat format,
		AiAgentIcons? icons,
		string? accent)
	{
		var session = entry.Session;
		var pending = requests.Where(request => request.SessionRef == entry.Ref).ToList();
		var isCurrent = snapshot.IsCurrent(entry);

		return new AiAgentRow(KeyOf(entry.Ref),
			entry.Ref,
			Next(pending)?.Ref,
			session.Title.Length > 0 ? session.Title : entry.ProviderName,
			!isCurrent ? Strings.Disconnected()
			: Next(pending) is { } next ? next.Request.Title
			: session.Activity is { IsEmpty: false } activity ? activity
			: AiAgentText.Status(session.Status),
			isCurrent
				? AiAgentText.StatusColor(snapshot.StatusOf(entry),
					AiAgentText.Accent(snapshot, entry.IntegrationId, session.AccentColor, accent))
				: AiAgentText.NeutralColor,
			pending.Count,
			format.Time(session.LastActivityAt ?? session.StartedAt, now),
			!isCurrent,
			icons?.For(entry));
	}

	private static AiAgentRow RequestRow(
		AiAgentSnapshot snapshot,
		AiAgentRequestEntry entry,
		DateTimeOffset now,
		AiAgentFormat format,
		AiAgentIcons? icons)
	{
		return new AiAgentRow(KeyOf(entry.Ref),
			null,
			entry.Ref,
			entry.Request.Title,
			entry.ProviderName.IsEmpty ? Strings.Status.WaitingForUser() : entry.ProviderName,
			AiAgentText.StatusColor(AiAgentSessionStatus.WaitingForUser),
			1,
			format.Time(entry.Request.CreatedAt, now),
			false,
			icons?.For(entry.IntegrationId, snapshot.FindSession(entry.SessionRef)?.Session.Icon));
	}

	private static AiAgentLimitRow LimitRow(
		AiAgentSnapshot snapshot,
		AiAgentAccountEntry account,
		AiAgentLimitEntry entry,
		DateTimeOffset now,
		bool remaining,
		bool showsAccount,
		AiAgentFormat format,
		string? accent)
	{
		var limit = entry.Limit;
		var scope = snapshot.ScopeOf(entry);
		var updated = account.IsCurrent ? default : format.Time(account.Account.UpdatedAt, now).Text;
		var used = AiAgentUsageMath.UsedPercent(limit);
		var shown = remaining && used is { } share ? Math.Max(0, 100 - share) : used;
		var percent = shown is { } value ? Math.Round(value).ToString("0", format.Culture) : null;

		return new AiAgentLimitRow(KeyOf(entry.Ref),
			limit.Name,
			scope,
			AiAgentSnapshot.Join(showsAccount ? account.Account.Name : null, scope),
			percent is null ? default : remaining ? Strings.PercentLeft(percent) : Strings.PercentUsed(percent),
			percent is null ? default : percent + "%",
			AiAgentText.Amount(limit, remaining, format.Culture),
			AiAgentText.Number(limit, remaining, format.Culture),
			AiAgentText.Unit(limit),
			account.IsCurrent ? AiAgentText.ResetsIn(limit.ResetsAt, now) : Outdated(account),
			updated.IsEmpty ? default : Strings.UpdatedAt(updated),
			shown is { } level ? Math.Clamp(level / 100, 0, 1) : null,
			account.IsCurrent
				? AiAgentText.UseColor(used ?? 0, AiAgentText.Accent(snapshot, account.IntegrationId, null, accent))
				: AiAgentText.NeutralColor,
			remaining ? Strings.LeftLabel() : Strings.UsedLabel(),
			!account.IsCurrent);
	}

	private static LocalizedText Outdated(AiAgentAccountEntry account)
	{
		return account.Account.StatusMessage is { IsEmpty: false } message ? message : Strings.Disconnected();
	}

	private static LocalizedText Source(AiAgentSessionEntry entry)
	{
		var session = entry.Session;

		return !string.IsNullOrEmpty(session.Project) ? session.Project
			: !string.IsNullOrEmpty(session.AgentName) ? session.AgentName
			: entry.ProviderName;
	}

	private static LocalizedText Empty(IReadOnlyList<AiAgentSectionState> sections, LocalizedText none)
	{
		return sections.Count == 0 ? Strings.NoProviders()
			: sections.Contains(AiAgentSectionState.Failed) ? Strings.Disconnected()
			: sections.All(section => section == AiAgentSectionState.Ready) ? none
			: MacroDeckStrings.Common.Loading();
	}

	private static LocalizedText NoUsage(AiAgentSnapshot snapshot, IReadOnlyList<AiAgentAccountEntry> accounts)
	{
		return accounts.Select(account => account.Account.StatusMessage)
				.FirstOrDefault(message => message is { IsEmpty: false })
			?? Empty([.. snapshot.Providers.Where(provider => provider.HasUsage).Select(provider => provider.Usage)],
				Strings.NoUsage());
	}

	private static int Urgency(AiAgentSessionEntry session, IReadOnlyList<AiAgentRequestEntry> requests)
	{
		if (requests.Any(request => request.SessionRef == session.Ref))
		{
			return 0;
		}

		return session.Session.Status switch
		{
			AiAgentSessionStatus.WaitingForUser => 1,
			AiAgentSessionStatus.Running => 2,
			AiAgentSessionStatus.Paused => 3,
			AiAgentSessionStatus.Idle or AiAgentSessionStatus.Unknown => 4,
			AiAgentSessionStatus.Failed => 5,
			_ => 6
		};
	}

	private static DateTimeOffset LastActivity(AiAgentSessionEntry session)
	{
		return session.Session.LastActivityAt ?? session.Session.StartedAt ?? DateTimeOffset.MinValue;
	}

	private static bool IsFinished(AiAgentSessionStatus status)
	{
		return status is AiAgentSessionStatus.Completed or AiAgentSessionStatus.Failed or AiAgentSessionStatus.Stopped;
	}

	private static bool IsAgent(IReadOnlyList<string> agents, AiAgentSessionEntry session)
	{
		return Matches(agents, session.Session.AgentName ?? string.Empty);
	}

	private static bool Matches(IReadOnlyList<string> selected, string value)
	{
		return selected.Count == 0 || selected.Contains(value, StringComparer.Ordinal);
	}
}
