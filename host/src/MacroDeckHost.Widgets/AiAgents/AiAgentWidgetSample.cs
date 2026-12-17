using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Widgets.Preview;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents.Sample;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentWidgetSample
{
	private const string Source = "sample";

	public static async Task<AiAgentSnapshot> BuildAsync(IWidgetSampleTextResolver text, DateTimeOffset now)
	{
		ArgumentNullException.ThrowIfNull(text);

		var agent = await text.ResolveAsync(Strings.Agent()).ConfigureAwait(false);

		async Task<AiAgentSessionEntry> Session(
			string id,
			LocalizedString title,
			AiAgentSessionStatus status,
			TimeSpan age,
			LocalizedText activity = default)
		{
			return new AiAgentSessionEntry(id,
				Source,
				agent,
				new AiAgentSession
				{
					Id = id,
					Title = await text.ResolveAsync(title).ConfigureAwait(false),
					AgentName = agent,
					Status = status,
					Activity = activity,
					LastActivityAt = now - age
				},
				false);
		}

		async Task<AiAgentLimitEntry> Limit(
			string id,
			LocalizedString name,
			AiAgentUsageLimit limit)
		{
			return new AiAgentLimitEntry(id,
				limit with { Id = id, Name = await text.ResolveAsync(name).ConfigureAwait(false) });
		}

		var activity = await text.ResolveAsync(Strings.Activity()).ConfigureAwait(false);

		return new AiAgentSnapshot([
				new AiAgentProviderEntry(Source,
					agent,
					true,
					true,
					true,
					AiAgentSectionState.Ready,
					AiAgentSectionState.Ready,
					AiAgentSectionState.Ready,
					false)
			],
			[
				await Session("login", Strings.SessionLogin(), AiAgentSessionStatus.WaitingForUser, TimeSpan.Zero)
					.ConfigureAwait(false),
				await Session("docs",
						Strings.SessionDocs(),
						AiAgentSessionStatus.Running,
						TimeSpan.FromMinutes(3),
						activity)
					.ConfigureAwait(false),
				await Session("tests", Strings.SessionTests(), AiAgentSessionStatus.Idle, TimeSpan.FromMinutes(48))
					.ConfigureAwait(false)
			],
			[
				new AiAgentRequestEntry("request",
					Source,
					agent,
					"login",
					new AiAgentRequest
					{
						Id = "request",
						SessionId = "login",
						Kind = AiAgentRequestKind.Approval,
						Title = await text.ResolveAsync(Strings.Request()).ConfigureAwait(false)
					},
					AiAgentRequestState.Open)
			],
			[
				new AiAgentAccountEntry("account",
					Source,
					agent,
					new AiAgentUsageAccount
					{
						Id = "account",
						Name = await text.ResolveAsync(Strings.Account()).ConfigureAwait(false),
						Availability = AiAgentUsageAvailability.Available
					},
					[
						await Limit("session",
								Strings.LimitSession(),
								new AiAgentUsageLimit
								{
									Id = "session",
									Name = string.Empty,
									UsedPercent = 42,
									ResetsAt = now + TimeSpan.FromMinutes(134)
								})
							.ConfigureAwait(false),
						await Limit("week",
								Strings.LimitWeek(),
								new AiAgentUsageLimit
								{
									Id = "week",
									Name = string.Empty,
									UsedPercent = 78,
									ResetsAt = now + TimeSpan.FromDays(3)
								})
							.ConfigureAwait(false),
						await Limit("budget",
								Strings.LimitBudget(),
								new AiAgentUsageLimit
								{
									Id = "budget",
									Name = string.Empty,
									Unit = AiAgentUsageUnits.Currency,
									Currency = "USD",
									Used = 12.5m,
									Limit = 50
								})
							.ConfigureAwait(false)
					],
					false)
			]);
	}
}
