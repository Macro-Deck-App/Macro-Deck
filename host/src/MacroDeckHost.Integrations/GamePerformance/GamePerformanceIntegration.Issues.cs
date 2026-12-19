using MacroDeck.Localization;
using MacroDeck.Sdk.Issues;
using MacroDeckHost.Integrations.GamePerformance.Native;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Issues;

namespace MacroDeckHost.Integrations.GamePerformance;

public sealed partial class GamePerformanceIntegration : IIntegrationIssueProvider
{
	internal const string PermissionMissingIssueId = "frame-data-permission-missing";
	internal const string SignOutPendingIssueId = "frame-data-sign-out-pending";
	internal const string UnavailableIssueId = "frame-data-unavailable";

	public Task<IReadOnlyList<IntegrationIssue>> GetIssuesAsync(CancellationToken cancellationToken = default)
	{
		CollectorAccess access;
		lock (_collectorSync)
		{
			if (_access == CollectorAccess.Ready && _source is { IsRunning: false })
			{
				_access = CollectorAccess.Unavailable;
			}

			access = _access;
		}

		IReadOnlyList<IntegrationIssue> issues = !IsInitialized
			? []
			: access switch
			{
				CollectorAccess.PermissionMissing =>
				[
					Issue(PermissionMissingIssueId,
						Strings.PermissionMissing.Title(),
						Strings.PermissionMissing.Description(),
						Strings.PermissionMissing.Action())
				],
				CollectorAccess.SignOutPending =>
				[
					Issue(SignOutPendingIssueId,
						Strings.SignOutPending.Title(),
						Strings.SignOutPending.Description(),
						Strings.CheckAgain())
				],
				CollectorAccess.Unavailable =>
				[
					Issue(UnavailableIssueId,
						Strings.Unavailable.Title(),
						Strings.Unavailable.Description(),
						Strings.CheckAgain())
				],
				_ => []
			};
		return Task.FromResult(issues);
	}

	public async Task<IssueResolution> ResolveIssueAsync(
		string issueId,
		CancellationToken cancellationToken = default)
	{
		if (!IsInitialized)
		{
			return IssueResolution.Failed();
		}

		if (issueId == PermissionMissingIssueId)
		{
			switch (await _machine.PerformanceLogUsers.GrantAsync(cancellationToken).ConfigureAwait(false))
			{
				case PermissionGrant.Declined:
					return IssueResolution.Failed(Strings.Declined());
				case PermissionGrant.Failed:
					return IssueResolution.Failed(Strings.GrantFailed());
			}

			lock (_collectorSync)
			{
				_granted = true;
			}

			return StartCollector() == CollectorAccess.Ready
				? IssueResolution.Ok(Strings.Ready())
				: IssueResolution.Ok(Strings.Granted());
		}

		return StartCollector() switch
		{
			CollectorAccess.Ready => IssueResolution.Ok(Strings.Ready()),
			CollectorAccess.SignOutPending => IssueResolution.Failed(Strings.StillSignOutPending()),
			CollectorAccess.PermissionMissing => IssueResolution.Failed(Strings.PermissionMissing.Description()),
			_ => IssueResolution.Failed(Strings.StillUnavailable())
		};
	}

	private static IntegrationIssue Issue(
		string id,
		LocalizedText title,
		LocalizedText description,
		LocalizedText action)
	{
		return new IntegrationIssue
		{
			Id = id,
			Title = title,
			Description = description,
			Severity = IntegrationIssueSeverity.Warning,
			ActionLabel = action
		};
	}
}
