using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Application.Backups;

public enum BackupPathRuleKind
{
	Directory,
	File,
	Prefix
}

public sealed record BackupPathRule(string Value, BackupPathRuleKind Kind);

public sealed record BackupComponentGroupDefinition(
	BackupComponentGroup Id,
	IReadOnlyList<BackupComponentGroup> Requires,
	IReadOnlyList<BackupPathRule> Paths,
	IReadOnlyList<string> Tables);

public static class BackupComponentGroups
{
	private const string StoreInstallationRecordsPath = "store/installations.json";

	/// <summary>
	/// Paths under the data root that are never archived. Derived state that the host rebuilds, plus the
	/// backup directories themselves - archiving those would nest a second full installation, key ring
	/// included, inside every backup taken while a restore is staged.
	/// </summary>
	public static readonly IReadOnlyList<string> ExcludedPrefixes =
	[
		"logs/",
		"backups/",
		"platform-tools/",
		"data/icons/staging/",
		"data/icons/fallback-cache/",
		"plugins/_staging/",
		"plugins/_cache/",
		"plugins/assets/"
	];

	public static readonly IReadOnlyList<BackupComponentGroupDefinition> All =
	[
		new(BackupComponentGroup.Icons, [], [Dir("data/icons"), Dir("data/fonts")], []),
		// The binding file travels with the variables it materializes: a restored profile whose Slider is
		// bound to a catalog variable would otherwise come back permanently unbound.
		new(BackupComponentGroup.Variables,
			[],
			[
				File("data/user-variables.json"),
				File("data/dynamic-variable-bindings.json"),
				File("data/shared-variables.json"),
				File("data/system-audio-devices.json"),
				File("data/email-inboxes.json")
			],
			[]),
		new(BackupComponentGroup.Integrations,
			[BackupComponentGroup.AppSettings, BackupComponentGroup.Accounts],
			// The Data Protection key ring and the escrow that recovers the key wrapping it, and nothing
			// else under keys/. The secret rows are meaningless without the ring that protected them,
			// and on another machine the ring is meaningless without the escrow, so all three move
			// together or not at all. Owner() returning null here would drop the escrow from every
			// archive silently and leave a stale one behind on restore.
			[
				Prefix("keys/key-"),
				File("keys/kek.escrow"),
				File("data/integration-states.json"),
				File("data/secret-lineage.json"),
				// Private integration state belongs with the config entries it describes. Profiles and
				// automations require Integrations, so names pinned here come back wherever they are used.
				Dir("data/integration-data")
			],
			["secret", "integration_config_entry"]),
		new(BackupComponentGroup.AppSettings,
			[BackupComponentGroup.Integrations],
			[File("config/adb-state.json"), Dir("resources"), Prefix("keys/public-tls."), Dir("data/themes")],
			["app_preference"]),
		new(BackupComponentGroup.Plugins,
			[BackupComponentGroup.Integrations],
			[
				Dir("plugins"),
				File("config/plugin-runtime.json"),
				File("config/plugin-capability-snapshots.json"),
				File("config/plugin-localization-catalogs.json")
			],
			["plugin_registration", "plugin_access_token", "plugin_trust_record"]),
		new(BackupComponentGroup.Scripts, [BackupComponentGroup.Integrations], [Dir("data/scripts")], []),
		new(BackupComponentGroup.Profiles,
			[
				BackupComponentGroup.Icons,
				BackupComponentGroup.Integrations,
				BackupComponentGroup.Plugins,
				BackupComponentGroup.Variables
			],
			[Dir("data/profiles"), File(StoreInstallationRecordsPath)],
			[]),
		new(BackupComponentGroup.Automations,
			[BackupComponentGroup.Scripts, BackupComponentGroup.Integrations, BackupComponentGroup.Variables],
			[Dir("data/automations")],
			[]),
		new(BackupComponentGroup.Accounts,
			[BackupComponentGroup.Profiles, BackupComponentGroup.Integrations],
			[File(AuthSigningKeyPath), File("keys/host-identity.key")],
			["app_user", "refresh_token", "device"])
	];

	public const string RecoveryKeyPreferencePrefix = "backups.recoveryKey";

	public const string AuthSigningKeyPath = "keys/auth-signing.key";

	/// <summary>
	/// Preference keys and the recovery key row are never overwritten by a restore of the app settings; the
	/// recovery key pointer only moves together with the secret table. Taking them from an
	/// archive would either point this installation at a secret row it does not have - orphaning every
	/// backup it owns - or give it the installation identity of the machine the archive came from, which
	/// is what the key ring's KEK store is keyed by.
	/// The onboarding flag, the last seen announcement, the rating prompt history and the GitHub star prompt flag
	/// are excluded for the same reason: they track what this installation has already shown its user, so a restore
	/// must neither resurrect a finished wizard, a seen announcement or a shown prompt nor erase one still owed.
	/// The identity flag records whether this installation ever issued a host identity key.
	/// </summary>
	public static readonly IReadOnlyList<string> PreferenceKeyDenyPrefixes =
	[
		RecoveryKeyPreferencePrefix,
		"telemetry.installationId",
		"onboarding.",
		"announcements.",
		"storeRatingPrompt.",
		"githubStarPrompt.",
		"identity.",
		"auth.",
		"backups.acceptedRecoveryKey",
		"connect."
	];

	public static readonly IReadOnlyList<string> KeptWhenMissingFromArchive =
	[
		"keys/host-identity.key",
		StoreInstallationRecordsPath
	];

	// The Store's records describe icon packs, plugins and profile templates. A restore that leaves any of
	// them out keeps the current records, so they never describe one installation's packs with another's.
	private static readonly IReadOnlyList<BackupComponentGroup> _storeInstallationRecordTargets =
	[
		BackupComponentGroup.Icons,
		BackupComponentGroup.Plugins,
		BackupComponentGroup.Profiles
	];

	public static IReadOnlyList<BackupComponentGroup> AllIds => [.. All.Select(definition => definition.Id)];

	public static BackupComponentGroupDefinition Definition(BackupComponentGroup id)
	{
		return All.First(definition => definition.Id == id);
	}

	public static bool IsExcluded(string relativePath)
	{
		return ExcludedPrefixes.Any(prefix => relativePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
	}

	public static bool IsSidecar(string relativePath)
	{
		return relativePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
			|| relativePath.Contains(".corrupt-", StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsRestorablePreferenceKey(string key)
	{
		return !PreferenceKeyDenyPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
	}

	public static bool IsRestoredWith(string relativePath, IReadOnlyCollection<BackupComponentGroup> selected)
	{
		if (Owner(relativePath) is not { } owner || !selected.Contains(owner))
		{
			return false;
		}

		return !Matches(File(StoreInstallationRecordsPath), relativePath)
			|| _storeInstallationRecordTargets.All(selected.Contains);
	}

	public static BackupComponentGroup? Owner(string relativePath)
	{
		foreach (var definition in All)
		{
			if (definition.Paths.Any(rule => Matches(rule, relativePath)))
			{
				return definition.Id;
			}
		}

		return null;
	}

	private static bool Matches(BackupPathRule rule, string relativePath)
	{
		return rule.Kind switch
		{
			BackupPathRuleKind.Directory => relativePath.StartsWith(rule.Value + "/",
				StringComparison.OrdinalIgnoreCase),
			// A durable JSON document can be published from its .bak or .tmp sidecar, so both belong to the
			// group of the document. Quarantined .corrupt- copies are never read back and stay unowned.
			BackupPathRuleKind.File => relativePath.Equals(rule.Value, StringComparison.OrdinalIgnoreCase)
				|| relativePath.Equals(rule.Value + ".bak", StringComparison.OrdinalIgnoreCase)
				|| relativePath.Equals(rule.Value + ".tmp", StringComparison.OrdinalIgnoreCase),
			BackupPathRuleKind.Prefix => relativePath.StartsWith(rule.Value, StringComparison.OrdinalIgnoreCase),
			_ => false
		};
	}

	private static BackupPathRule Dir(string value)
	{
		return new BackupPathRule(value, BackupPathRuleKind.Directory);
	}

	private static BackupPathRule File(string value)
	{
		return new BackupPathRule(value, BackupPathRuleKind.File);
	}

	private static BackupPathRule Prefix(string value)
	{
		return new BackupPathRule(value, BackupPathRuleKind.Prefix);
	}
}
