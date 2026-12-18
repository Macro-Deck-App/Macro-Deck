using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.AiAgents.Variables;

namespace MacroDeckHost.Application.AiAgents;

public sealed partial class AiAgentVariablePublisher : IHostedService, IDisposable
{
	public static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

	public const string TotalsStem = "ai_agents";

	public const string OpenRequestsSuffix = "open_requests";
	public const string OpenApprovalsSuffix = "open_approvals";
	public const string OpenQuestionsSuffix = "open_questions";
	public const string RunningSessionsSuffix = "running_sessions";
	public const string WaitingSessionsSuffix = "waiting_sessions";
	public const string UsedPercentSuffix = "used_percent";
	public const string RemainingPercentSuffix = "remaining_percent";
	public const string ResetsInSuffix = "resets_in_minutes";
	public const string CurrentSuffix = "current";

	private const string ProviderPrefix = "ai_agent_";
	private const string LimitPrefix = "ai_limit_";
	private const string PercentUnit = "%";
	private const string FallbackSlug = "agent";
	private const int MaxSlugLength = 40;
	private const int HashLength = 8;

	private static readonly string[] _countSuffixes =
	[
		OpenRequestsSuffix,
		OpenApprovalsSuffix,
		OpenQuestionsSuffix,
		RunningSessionsSuffix,
		WaitingSessionsSuffix
	];

	private readonly IAiAgentHub _hub;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly ILocalizationResolver _localization;
	private readonly TimeProvider _time;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly HashSet<string> _owners = new(StringComparer.Ordinal);
	private ITimer? _tick;
	private Task _worker = Task.CompletedTask;
	private bool _pending;
	private bool _running;
	private bool _stopped;
	private bool _discovered;

	public AiAgentVariablePublisher(
		IAiAgentHub hub,
		IServiceScopeFactory scopeFactory,
		ILocalizationResolver localization,
		TimeProvider time,
		ILogger logger)
	{
		_hub = hub;
		_scopeFactory = scopeFactory;
		_localization = localization;
		_time = time;
		_logger = logger.ForContext<AiAgentVariablePublisher>();
	}

	public Task StartAsync(CancellationToken cancellationToken)
	{
		_hub.Changed += Request;
		_tick = _time.CreateTimer(_ => OnTick(), null, TickInterval, TickInterval);
		Request();
		return Task.CompletedTask;
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		_hub.Changed -= Request;
		Task worker;
		lock (_gate)
		{
			_stopped = true;
			worker = _worker;
		}

		_tick?.Dispose();
		await worker.WaitAsync(cancellationToken);
	}

	public void Dispose()
	{
		_tick?.Dispose();
	}

	private void OnTick()
	{
		if (_hub.Snapshot.Accounts.Any(account => account.Limits.Any(entry => entry.Limit.ResetsAt is not null)))
		{
			Request();
		}
	}

	private void Request()
	{
		lock (_gate)
		{
			if (_stopped)
			{
				return;
			}

			_pending = true;
			if (!_running)
			{
				_running = true;
				_worker = Task.Run(DrainAsync);
			}
		}
	}

	private async Task DrainAsync()
	{
		while (true)
		{
			lock (_gate)
			{
				if (!_pending || _stopped)
				{
					_running = false;
					return;
				}

				_pending = false;
			}

			try
			{
				await SyncAsync(_hub.Snapshot, _time.GetUtcNow());
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Warning(exception, "Could not update the AI agent variables");
			}
		}
	}

	private async Task SyncAsync(AiAgentSnapshot snapshot, DateTimeOffset now)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		var variables = scope.ServiceProvider.GetRequiredService<IVariableService>();

		// Variables of a provider that is not there after a restart would otherwise keep their old counts.
		if (!_discovered)
		{
			foreach (var variable in await variables.GetAll())
			{
				if (variable is { PublishedByHost: true, OwnerIntegrationId: { } owner }
					&& (ProviderNameRegex().IsMatch(variable.Name) || LimitNameRegex().IsMatch(variable.Name)))
				{
					_owners.Add(owner);
				}
			}

			_discovered = true;
		}

		await SyncTotalsAsync(variables, snapshot);

		foreach (var provider in snapshot.Providers)
		{
			_owners.Add(provider.IntegrationId);
		}

		foreach (var owner in _owners.ToList())
		{
			try
			{
				var provider = snapshot.Providers.FirstOrDefault(entry
					=> string.Equals(entry.IntegrationId, owner, StringComparison.Ordinal));
				await SyncOwnerAsync(variables, owner, provider, snapshot, now);
				if (provider is null)
				{
					_owners.Remove(owner);
				}
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Warning(exception, "Could not update the AI agent variables of '{IntegrationId}'", owner);
			}
		}
	}

	private async Task SyncTotalsAsync(IVariableService variables, AiAgentSnapshot snapshot)
	{
		var existing = (await variables.GetByOwnerIntegration(AiAgentWidgetTypes.OwnerId))
			.Where(variable => variable.PublishedByHost)
			.ToDictionary(variable => variable.Name, StringComparer.Ordinal);
		var group = new Group(TotalsStem);
		foreach (var suffix in _countSuffixes)
		{
			if (existing.TryGetValue($"{TotalsStem}_{suffix}", out var variable))
			{
				group.Variables[suffix] = variable;
			}
		}

		await WriteCountsAsync(variables,
			AiAgentWidgetTypes.OwnerId,
			group,
			AppStrings.Integrations.AiAgents.Name(),
			Counts.Of(snapshot, null, true, true));
	}

	private async Task SyncOwnerAsync(
		IVariableService variables,
		string owner,
		AiAgentProviderEntry? provider,
		AiAgentSnapshot snapshot,
		DateTimeOffset now)
	{
		var (providerGroups, limitGroups) = GroupsOf(await variables.GetByOwnerIntegration(owner));
		var providerHash = HashOf(owner);

		if (provider is not null)
		{
			if (!providerGroups.TryGetValue(providerHash, out var group))
			{
				group = new Group($"{ProviderPrefix}{Slug(Resolve(provider.Name))}_{providerHash}");
			}

			await WriteCountsAsync(variables,
				owner,
				group,
				provider.Name,
				Counts.Of(snapshot, owner, provider.HasInteractions, provider.HasSessions));
		}
		else if (providerGroups.TryGetValue(providerHash, out var withdrawn))
		{
			await WriteCountsAsync(variables, owner, withdrawn, default, default);
		}

		var listed = new HashSet<string>(StringComparer.Ordinal);
		foreach (var account in snapshot.Accounts.Where(entry
			=> string.Equals(entry.IntegrationId, owner, StringComparison.Ordinal)))
		{
			foreach (var limit in account.Limits)
			{
				var hash = HashOf(limit.Ref);
				listed.Add(hash);
				if (!limitGroups.TryGetValue(hash, out var group))
				{
					var slug = Slug(Resolve(account.ProviderName),
						Resolve(limit.Limit.Name),
						account.Account.Name,
						snapshot.ScopeOf(limit));
					group = new Group($"{LimitPrefix}{slug}_{hash}");
				}

				await WriteLimitAsync(variables, owner, group, snapshot, account, limit, now);
			}
		}

		// A limit a provider no longer reports while its usage is up to date is gone for good; one that is
		// missing because the provider is away or failed may come back.
		var gone = provider is { HasUsage: true, Usage: AiAgentSectionState.Ready };
		foreach (var (hash, group) in limitGroups)
		{
			if (listed.Contains(hash))
			{
				continue;
			}

			if (gone)
			{
				foreach (var variable in group.Variables.Values)
				{
					await variables.DeleteIntegrationVariable(owner, variable.Id);
				}

				continue;
			}

			await ReportExistingAsync(variables, owner, group, CurrentSuffix, false);
			await ReportExistingAsync(variables, owner, group, ResetsInSuffix, 0);
		}
	}

	private async Task WriteCountsAsync(
		IVariableService variables,
		string owner,
		Group group,
		LocalizedText name,
		Counts counts)
	{
		if (name.IsEmpty)
		{
			foreach (var suffix in _countSuffixes)
			{
				await ReportExistingAsync(variables, owner, group, suffix, 0);
			}

			return;
		}

		await UpsertAsync(variables,
			owner,
			group,
			OpenRequestsSuffix,
			VariableType.Numeric,
			null,
			Strings.OpenRequests(name),
			counts.Requests);
		await UpsertAsync(variables,
			owner,
			group,
			OpenApprovalsSuffix,
			VariableType.Numeric,
			null,
			Strings.OpenApprovals(name),
			counts.Approvals);
		await UpsertAsync(variables,
			owner,
			group,
			OpenQuestionsSuffix,
			VariableType.Numeric,
			null,
			Strings.OpenQuestions(name),
			counts.Questions);
		await UpsertAsync(variables,
			owner,
			group,
			RunningSessionsSuffix,
			VariableType.Numeric,
			null,
			Strings.RunningSessions(name),
			counts.Running);
		await UpsertAsync(variables,
			owner,
			group,
			WaitingSessionsSuffix,
			VariableType.Numeric,
			null,
			Strings.WaitingSessions(name),
			counts.Waiting);
	}

	private async Task WriteLimitAsync(
		IVariableService variables,
		string owner,
		Group group,
		AiAgentSnapshot snapshot,
		AiAgentAccountEntry account,
		AiAgentLimitEntry entry,
		DateTimeOffset now)
	{
		var limit = entry.Limit;
		var limitName = Strings.LimitWithScope(limit.Name,
			AiAgentSnapshot.Join(account.Account.Name, snapshot.ScopeOf(entry)));
		var used = AiAgentUsageMath.UsedPercent(limit);

		await UpsertAsync(variables,
			owner,
			group,
			UsedPercentSuffix,
			VariableType.Numeric,
			PercentUnit,
			Strings.LimitUsed(account.ProviderName, limitName),
			used is { } usedPercent ? Math.Round(usedPercent) : null);
		await UpsertAsync(variables,
			owner,
			group,
			RemainingPercentSuffix,
			VariableType.Numeric,
			PercentUnit,
			Strings.LimitRemaining(account.ProviderName, limitName),
			used is { } remainingFrom ? Math.Max(0, 100 - Math.Round(remainingFrom)) : null);
		await UpsertAsync(variables,
			owner,
			group,
			ResetsInSuffix,
			VariableType.Numeric,
			null,
			Strings.LimitResetsIn(account.ProviderName, limitName),
			MinutesUntil(limit.ResetsAt, now));
		await UpsertAsync(variables,
			owner,
			group,
			CurrentSuffix,
			VariableType.Boolean,
			null,
			Strings.LimitCurrent(account.ProviderName, limitName),
			account.IsCurrent);
	}

	private async Task UpsertAsync(
		IVariableService variables,
		string owner,
		Group group,
		string suffix,
		VariableType type,
		string? unit,
		LocalizedText displayName,
		object? value)
	{
		if (value is null)
		{
			return;
		}

		if (group.Variables.TryGetValue(suffix, out var existing))
		{
			await ReportAsync(variables, owner, existing, value);
			return;
		}

		var name = $"{group.Stem}_{suffix}";
		var created = await variables.CreateIntegrationVariable(owner,
			name,
			VariableScope.Global,
			null,
			type,
			value,
			type == VariableType.Numeric ? 0 : null,
			declaration: new VariableDeclaration
			{
				Presentation = new VariablePresentation(displayName, null, default),
				DecimalPlaces = type == VariableType.Numeric ? 0 : null,
				Unit = unit
			},
			// Pushed, not polled: an unchanged count is never reported again, so a polled one would go stale.
			updateMode: VariableUpdateMode.Pushed,
			publishedByHost: true);
		if (!created.Success || created.Data is null)
		{
			_logger.Warning("Could not create the AI agent variable '{Name}' of '{IntegrationId}': {Error}",
				name,
				owner,
				created.ErrorMessage);
			return;
		}

		group.Variables[suffix] = created.Data;
	}

	private async Task ReportExistingAsync(
		IVariableService variables,
		string owner,
		Group group,
		string suffix,
		object value)
	{
		if (group.Variables.TryGetValue(suffix, out var variable))
		{
			await ReportAsync(variables, owner, variable, value);
		}
	}

	private async Task ReportAsync(IVariableService variables, string owner, VariableEntity variable, object value)
	{
		if (string.Equals(variable.Value,
			VariableValueSerializer.Serialize(variable.Type, value, variable.DecimalPlaces),
			StringComparison.Ordinal))
		{
			return;
		}

		var reported = await variables.ReportIntegrationVariableValue(owner, variable.Id, value);
		if (!reported.Success && reported.Error != VariableError.NotFound)
		{
			_logger.Warning("Could not update the AI agent variable '{Name}' of '{IntegrationId}': {Error}",
				variable.Name,
				owner,
				reported.ErrorMessage);
		}
	}

	private string Resolve(LocalizedText text)
	{
		return _localization.Resolve(text, null) ?? string.Empty;
	}

	private static (Dictionary<string, Group> Providers, Dictionary<string, Group> Limits) GroupsOf(
		IReadOnlyList<VariableEntity> variables)
	{
		var providers = new Dictionary<string, Group>(StringComparer.Ordinal);
		var limits = new Dictionary<string, Group>(StringComparer.Ordinal);
		foreach (var variable in variables)
		{
			if (!variable.PublishedByHost)
			{
				continue;
			}

			var (groups, match) = ProviderNameRegex().Match(variable.Name) is { Success: true } provider
				? (providers, provider)
				: (limits, LimitNameRegex().Match(variable.Name));
			if (!match.Success)
			{
				continue;
			}

			var hash = match.Groups["hash"].Value;
			if (!groups.TryGetValue(hash, out var group))
			{
				group = new Group(match.Groups["stem"].Value);
				groups[hash] = group;
			}

			group.Variables[match.Groups["suffix"].Value] = variable;
		}

		return (providers, limits);
	}

	private static int MinutesUntil(DateTimeOffset? resetsAt, DateTimeOffset now)
	{
		return resetsAt is { } at && at > now
			? (int)Math.Min(int.MaxValue, Math.Ceiling((at - now).TotalMinutes))
			: 0;
	}

	private static string HashOf(string reference)
	{
		return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(reference)))[..HashLength];
	}

	private static string Slug(params IEnumerable<string?> parts)
	{
		var name = string.Join(' ', parts.Where(part => !string.IsNullOrWhiteSpace(part)));
		var builder = new StringBuilder(name.Length);
		foreach (var character in name)
		{
			var mapped = char.IsAsciiLetterOrDigit(character) ? char.ToLowerInvariant(character) : '_';
			if (mapped != '_' || builder.Length > 0 && builder[^1] != '_')
			{
				builder.Append(mapped);
			}
		}

		var slug = builder.ToString().Trim('_');
		if (slug.Length > MaxSlugLength)
		{
			slug = slug[..MaxSlugLength].TrimEnd('_');
		}

		return slug.Length == 0 ? FallbackSlug : slug;
	}

	[GeneratedRegex(
		"^(?<stem>ai_agent_(?:[a-z0-9_]*_)?(?<hash>[0-9a-f]{8}))_(?<suffix>open_requests|open_approvals|open_questions|running_sessions|waiting_sessions)$")]
	private static partial Regex ProviderNameRegex();

	[GeneratedRegex(
		"^(?<stem>ai_limit_(?:[a-z0-9_]*_)?(?<hash>[0-9a-f]{8}))_(?<suffix>used_percent|remaining_percent|resets_in_minutes|current)$")]
	private static partial Regex LimitNameRegex();

	private readonly record struct Counts(int? Requests, int? Approvals, int? Questions, int? Running, int? Waiting)
	{
		public static Counts Of(AiAgentSnapshot snapshot, string? owner, bool hasRequests, bool hasSessions)
		{
			var requests = snapshot.Requests
				.Where(entry => entry.State == AiAgentRequestState.Open && Owns(entry.IntegrationId))
				.ToList();
			var sessions = snapshot.Sessions
				.Where(entry => Owns(entry.IntegrationId) && snapshot.IsCurrent(entry))
				.Select(snapshot.StatusOf)
				.ToList();
			return new Counts(hasRequests ? requests.Count : null,
				hasRequests
					? requests.Count(entry
						=> entry.Request.Kind is AiAgentRequestKind.Approval or AiAgentRequestKind.Confirmation)
					: null,
				hasRequests
					? requests.Count(entry => entry.Request.Kind is AiAgentRequestKind.SingleChoice
						or AiAgentRequestKind.MultipleChoice
						or AiAgentRequestKind.Text)
					: null,
				hasSessions ? sessions.Count(status => status == AiAgentSessionStatus.Running) : null,
				hasSessions ? sessions.Count(status => status == AiAgentSessionStatus.WaitingForUser) : null);

			bool Owns(string integrationId)
			{
				return owner is null || string.Equals(integrationId, owner, StringComparison.Ordinal);
			}
		}
	}

	private sealed class Group(string stem)
	{
		public string Stem { get; } = stem;

		public Dictionary<string, VariableEntity> Variables { get; } = new(StringComparer.Ordinal);
	}
}
