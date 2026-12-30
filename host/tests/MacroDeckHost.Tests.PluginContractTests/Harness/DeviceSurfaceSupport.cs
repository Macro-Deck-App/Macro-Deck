using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Devices;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Devices.Surfaces;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Profiles;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Transport.Messages.Folders;
using MacroDeckHost.Application.Ui.Transport.Messages.Profiles;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Domain.Icons;
using MacroDeck.Sdk.Profiles;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.Colors;

namespace MacroDeckHost.Tests.PluginContractTests.Harness;

/// <summary>Walks a serialized frame so a trust-boundary assertion can be made about every key and
/// every string value it carries, at any depth, rather than about a typed view of it.</summary>
internal static class JsonFrame
{
	public static IReadOnlyList<string> Keys(JsonElement element)
	{
		var keys = new List<string>();
		Walk(element, keys, null);
		return keys;
	}

	public static IReadOnlyList<string> StringValues(JsonElement element)
	{
		var values = new List<string>();
		Walk(element, null, values);
		return values;
	}

	private static void Walk(JsonElement element, List<string>? keys, List<string>? values)
	{
		switch (element.ValueKind)
		{
			case JsonValueKind.Object:
				foreach (var property in element.EnumerateObject())
				{
					keys?.Add(property.Name);
					Walk(property.Value, keys, values);
				}

				break;

			case JsonValueKind.Array:
				foreach (var item in element.EnumerateArray())
				{
					Walk(item, keys, values);
				}

				break;

			case JsonValueKind.String:
				values?.Add(element.GetString()!);
				break;
		}
	}
}

/// <summary>An <see cref="IDeviceSurfaceService" /> that records what the host callback router asked of
/// it. The service's own behaviour is a host concern proven by its unit tests; what a contract test has
/// to prove is that a plugin's call reaches it at all, for the right device, and comes back correctly.</summary>
internal sealed class RecordingDeviceSurfaceService : IDeviceSurfaceService
{
	public List<(Guid DeviceId, DeviceInteraction Interaction)> Interactions { get; } = [];

	public List<(Guid DeviceId, string IconId, int? Size, string? KnownETag)> IconRequests { get; } = [];

	public List<(Guid DeviceId, string WidgetId, string? KnownETag)> WidgetIconRequests { get; } = [];

	public List<(Guid DeviceId, string? Reason)> Closes { get; } = [];

	public DeviceInteractionOutcome NextOutcome { get; set; } = DeviceInteractionOutcome.Accepted;

	public DeviceIconImage? NextIcon { get; set; }

	public DeviceWidgetIconImage? NextWidgetIcon { get; set; }

	public List<(Guid DeviceId, int Row, int Column)> KeyImageRequests { get; } = [];

	public DeviceKeyImage? NextKeyImage { get; set; }

	public Func<Guid, int, int, DeviceKeyImage?>? KeyImageAnswer { get; set; }

	public int KeyImageCells { get; set; }

	public int KeyImageCellCount(string providerId)
	{
		return KeyImageCells;
	}

	public bool IsOpen(Guid deviceId)
	{
		return true;
	}

	public Task OpenAsync(
		Guid deviceId,
		string providerId,
		string providerDeviceId,
		CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}

	public Task CloseAsync(Guid deviceId, string? reason, CancellationToken cancellationToken = default)
	{
		Closes.Add((deviceId, reason));
		return Task.CompletedTask;
	}

	public Task<bool> NavigateAsync(
		Guid deviceId,
		DeckNavigationCommand command,
		CancellationToken cancellationToken = default)
	{
		return Task.FromResult(true);
	}

	public Task<DeviceInteractionOutcome> SubmitInteractionAsync(
		Guid deviceId,
		DeviceInteraction interaction,
		CancellationToken cancellationToken = default)
	{
		Interactions.Add((deviceId, interaction));
		return Task.FromResult(NextOutcome);
	}

	public Task<DeviceIconImage?> GetIconAsync(
		Guid deviceId,
		string iconId,
		int? size = null,
		string? knownETag = null,
		CancellationToken cancellationToken = default)
	{
		IconRequests.Add((deviceId, iconId, size, knownETag));
		return Task.FromResult(NextIcon);
	}

	public Task<DeviceWidgetIconImage?> GetWidgetIconAsync(
		Guid deviceId,
		string widgetId,
		string? knownETag = null,
		CancellationToken cancellationToken = default)
	{
		WidgetIconRequests.Add((deviceId, widgetId, knownETag));
		return Task.FromResult(NextWidgetIcon);
	}

	public Task<DeviceKeyImage?> GetKeyImageAsync(
		Guid deviceId,
		int row,
		int column,
		CancellationToken cancellationToken = default)
	{
		KeyImageRequests.Add((deviceId, row, column));
		return Task.FromResult(KeyImageAnswer is { } answer ? answer(deviceId, row, column) : NextKeyImage);
	}

	public Task InvalidateAsync(CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}

	public Task InvalidateAsync(Guid deviceId, CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}

	public Task SetPresenceAsync(Guid deviceId, bool online, CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}
}

/// <summary>A one-profile, one-folder deck the real <see cref="DeviceSurfaceBuilder" /> can project.</summary>
internal sealed class ContractProfileRegistry : IProfileRegistry
{
	private readonly List<Profile> _profiles = [];
	private readonly Dictionary<string, List<Folder>> _folders = new(StringComparer.Ordinal);

	public void AddProfile(Profile profile)
	{
		_profiles.Add(profile);
	}

	public void SetFolders(string profileId, params Folder[] folders)
	{
		_folders[profileId] = [.. folders];
	}

	public IReadOnlyList<Profile> GetProfiles()
	{
		return _profiles;
	}

	public IReadOnlyList<Folder> GetFoldersForProfile(string profileId)
	{
		return _folders.TryGetValue(profileId, out var folders) ? folders : [];
	}

	public bool IsVirtual(string profileId)
	{
		return profileId.Contains("::", StringComparison.Ordinal);
	}

	public Widget? FindVirtualWidget(string widgetId)
	{
		return null;
	}

	public Task<bool> RouteWidgetInteraction(string folderId, string widgetId, WidgetInteraction interaction)
	{
		return Task.FromResult(false);
	}
}

internal sealed class ContractWidgetStates : IWidgetStateService
{
	private readonly Dictionary<Guid, WidgetStateResolution> _states = [];

	public void Set(Guid widgetId, string stateId, string label)
	{
		_states[widgetId] = new WidgetStateResolution(stateId,
			LocalizedText.FromLiteral(label),
			[],
			false);
	}

	public Task<WidgetStateResolution?> Resolve(Guid widgetId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(_states.GetValueOrDefault(widgetId));
	}

	public TimeSpan? GetProviderPollInterval(Guid widgetId)
	{
		return null;
	}
}

internal sealed class ContractWidgetIcons : IWidgetIconService
{
	private readonly Dictionary<Guid, WidgetIconResolution> _resolutions = [];

	public void Set(Guid widgetId, WidgetIconResolution resolution)
	{
		_resolutions[widgetId] = resolution;
	}

	public Task<WidgetIconResolution> Resolve(Guid widgetId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(_resolutions.GetValueOrDefault(widgetId, WidgetIconResolution.Inactive));
	}

	public Task<WidgetIconResolution> Resolve(
		Guid widgetId,
		WidgetIconLimit limit,
		CancellationToken cancellationToken = default)
	{
		return Resolve(widgetId, cancellationToken);
	}

	public Task<WidgetIconResolution> ResolveDraft(
		string? data,
		string resourceKey,
		CancellationToken cancellationToken = default)
	{
		return Task.FromResult(WidgetIconResolution.Inactive);
	}

	public TimeSpan? GetProviderPollInterval(Guid widgetId)
	{
		return null;
	}
}

internal sealed class ContractLabelText : ILabelTextService
{
	public Task<LabelTexts> ResolveTexts(Guid widgetId, string state, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(LabelTexts.None);
	}

	public Task<string?> ResolvePreview(LabelImagePreviewRequest request, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<string?>(null);
	}
}

internal sealed class ContractNoDefaultShortPress : IWidgetDefaultShortPress
{
	public string? FlowsSourceFor(WidgetEntity widget, bool fromDevice)
	{
		return null;
	}

	public bool RunsOnDevices(string widgetType)
	{
		return false;
	}
}

internal sealed class ContractIconPacks : IIconPackCache
{
	public Task InitializeCache()
	{
		return Task.CompletedTask;
	}

	public IconPackEntity? GetPackById(Guid id)
	{
		return null;
	}

	public List<IconPackEntity> GetAllPacks()
	{
		return [];
	}

	public IconPackEntity? GetDefaultPack()
	{
		return null;
	}

	public Task AddOrUpdatePack(IconPackEntity pack)
	{
		return Task.CompletedTask;
	}

	public Task RemovePack(Guid id)
	{
		return Task.CompletedTask;
	}

	public IconEntity? GetIconById(Guid iconId)
	{
		return null;
	}

	public IReadOnlyList<IconEntity> GetAppearances(Guid parentId)
	{
		return [];
	}

	public List<IconEntity> GetIconsByPackId(Guid packId)
	{
		return [];
	}

	public List<IconEntity> GetIconsByBatchId(Guid batchId)
	{
		return [];
	}

	public List<IconEntity> GetIconsByState(params IconProcessingState[] states)
	{
		return [];
	}

	public int GetIconCount(Guid packId)
	{
		return 0;
	}

	public IconEntity? FindBySourceContentHash(SourceContentHash hash, Guid? withinPackId = null)
	{
		return null;
	}

	public IconEntity? FindByMasterContentHash(MasterContentHash hash, Guid? withinPackId = null)
	{
		return null;
	}

	public List<IconEntity> GetIconsMissingMasterContentHash()
	{
		return [];
	}

	public Task AddIcons(Guid packId, IReadOnlyList<IconEntity> icons)
	{
		return Task.CompletedTask;
	}

	public Task UpdateIcon(IconEntity icon)
	{
		return Task.CompletedTask;
	}

	public Task RemoveIcon(Guid iconId)
	{
		return Task.CompletedTask;
	}

	public Task RemoveIcons(Guid packId, IReadOnlyList<Guid> iconIds)
	{
		return Task.CompletedTask;
	}

	public Task FlushPendingWrites()
	{
		return Task.CompletedTask;
	}
}

/// <summary>Answers the active culture and refuses everything else, so a preference reached by accident
/// fails loudly instead of quietly standing in for something.</summary>
internal sealed class ContractAppPreferences : IAppPreferenceService
{
	public Task<LocalizationSettings> GetLocalization()
	{
		return Task.FromResult(new LocalizationSettings("en"));
	}

	public Task<LocalizationSettings> SetLocalization(string? culture)
	{
		throw new NotSupportedException();
	}

	public Task<string> GetTimeFormat()
	{
		return Task.FromResult(AppPreferenceService.TimeFormatSystem);
	}

	public Task<string> SetTimeFormat(string? timeFormat)
	{
		throw new NotSupportedException();
	}

	public Task<AppearanceSettings> GetAppearance()
	{
		throw new NotSupportedException();
	}

	public Task<AppearanceSettings> SetAppearance(string? themeMode, string? accentColor, string? fontFamily)
	{
		throw new NotSupportedException();
	}

	public Task<AppearanceSettings> SetTheme(string themeId)
	{
		throw new NotSupportedException();
	}

	public Task<Guid> GetInstallationId()
	{
		throw new NotSupportedException();
	}

	public Task<byte[]> GetAdbDeviceIdKey()
	{
		throw new NotSupportedException();
	}

	public Task<LoggingSettings> GetLogging()
	{
		throw new NotSupportedException();
	}

	public Task<LoggingSettings> SetLogging(LogEntryLevel? minimumLevel)
	{
		throw new NotSupportedException();
	}

	public Task<NetworkSettings> GetNetwork()
	{
		throw new NotSupportedException();
	}

	public Task<NetworkSettings> SetNetwork(
		int? publicPort,
		bool? tlsEnabled = null,
		string? tlsMode = null,
		int? tlsHttpsPort = null,
		bool? discoveryEnabled = null,
		bool? reverseProxyTrusted = null)
	{
		throw new NotSupportedException();
	}

	public Task<AdbSettings> GetAdb()
	{
		throw new NotSupportedException();
	}

	public Task<AdbSettings> SetAdb(
		bool? enabled,
		string? executablePath,
		bool? usbConnectionsEnabled,
		string? defaultDeviceSerial,
		bool? stopServerOnExit,
		bool allowPlugins)
	{
		throw new NotSupportedException();
	}

	public Task<NativeUsbSettings> GetNativeUsb()
	{
		throw new NotSupportedException();
	}

	public Task<NativeUsbSettings> SetNativeUsb(bool? enabled, IReadOnlyList<RememberedUsbDevice>? rememberedDevices)
	{
		throw new NotSupportedException();
	}

	public Task<DeveloperSettings> GetDeveloper()
	{
		throw new NotSupportedException();
	}

	public Task<DeveloperSettings> SetDeveloper(bool? enabled)
	{
		throw new NotSupportedException();
	}

	public Task<OnboardingSettings> GetOnboarding()
	{
		throw new NotSupportedException();
	}

	public Task<OnboardingSettings> SetOnboarding(bool? pending)
	{
		throw new NotSupportedException();
	}

	public Task<LockScreenSettings> GetLockScreen()
	{
		throw new NotSupportedException();
	}

	public Task<LockScreenSettings> SetLockScreen(bool? enabled)
	{
		throw new NotSupportedException();
	}

	public Task<BackupSettings> GetBackups()
	{
		throw new NotSupportedException();
	}

	public Task<BackupSettings> SetBackups(
		string? scheduleFrequency,
		string? scheduleTimeOfDay,
		string? scheduleDayOfWeek,
		int? scheduleDayOfMonth,
		string? retentionPolicy,
		int? retentionKeepLatest,
		bool? beforeHostUpdate,
		bool? beforePluginUpdate)
	{
		throw new NotSupportedException();
	}

	public Task<DateTimeOffset?> GetBackupScheduleLastRun()
	{
		throw new NotSupportedException();
	}

	public Task SetBackupScheduleLastRun(DateTimeOffset value)
	{
		throw new NotSupportedException();
	}

	public Task<ExtensionSettings> GetExtensions()
	{
		throw new NotSupportedException();
	}

	public Task<ExtensionSettings> SetExtensions(
		bool? storeEnabled,
		bool? checkForUpdates,
		bool? notifyOnUpdates,
		int? refreshIntervalMinutes,
		bool? autoUpdate = null,
		bool? askForRatings = null)
	{
		throw new NotSupportedException();
	}
}

/// <summary>The deck the contract tests project: one profile, one folder, and a widget whose stored data
/// carries everything a provider must never be handed.</summary>
internal static class ContractDeck
{
	public const string ProfileId = "studio";
	public const string FolderId = "home";
	public const string LightsFolderId = "lights";

	/// <summary>The device's own layout reference, echoed back verbatim. It says 3x2; the surface's grid
	/// is the profile's, and the two are deliberately different so a test cannot confuse them.</summary>
	public const string LayoutReference = "com.example.contract::3x2";

	public static readonly Guid WidgetId = new("11111111-2222-3333-4444-555555555555");

	public static readonly Guid LightsWidgetId = new("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

	public static readonly Guid IconId = new("66666666-7777-8888-9999-aaaaaaaaaaaa");

	/// <summary>Stored widget data of the shape the host persists: the flow definitions, the state
	/// mapping and a stored secret reference all live here and none of them may travel.</summary>
	public static readonly string WidgetData = JsonSerializer.Serialize(
		new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			["label"] = "Record",
			["iconId"] = IconId.ToString(),
			["secretHash"] = "sh_do_not_ship",
			["stateMapping"] = new Dictionary<string, object?>(StringComparer.Ordinal)
			{
				["rules"] = new[]
				{
					new Dictionary<string, object?>(StringComparer.Ordinal)
					{
						["id"] = "r1", ["stateId"] = "on",
						["when"] = new Dictionary<string, object?>(StringComparer.Ordinal)
					}
				}
			},
			["flows"] = new[]
			{
				new Dictionary<string, object?>(StringComparer.Ordinal)
				{
					["triggerType"] = "onShortPress",
					["nodes"] = new[]
					{
						new Dictionary<string, object?>(StringComparer.Ordinal)
							{ ["id"] = "n1", ["actionId"] = "secret" }
					}
				}
			}
		});

	public static DeviceSurfaceBuilder Builder()
	{
		return Builder(Registry());
	}

	public static DeviceSurfaceBuilder Builder(ContractProfileRegistry profiles, IColorReferenceResolver? colors = null)
	{
		return new DeviceSurfaceBuilder(profiles,
			new ContractWidgetStates(),
			new ContractWidgetIcons(),
			new ContractLabelText(),
			new LocalizationResolver(new LocalizationCatalogRegistry()),
			new ContractAppPreferences(),
			new ContractIconPacks(),
			new ContractNoDefaultShortPress(),
			colors ?? new ColorReferenceResolver(new VariableRegistry()),
			Serilog.Core.Logger.None);
	}

	/// <summary>The deck itself: a Studio profile whose default grid is 3x5, a Home folder that inherits
	/// it, and a Lights folder to navigate to.</summary>
	public static ContractProfileRegistry Registry()
	{
		var profiles = new ContractProfileRegistry();
		profiles.AddProfile(new Profile
		{
			Id = ProfileId, Name = "Studio", DefaultRows = 3, DefaultColumns = 5, DefaultBackgroundColor = "#101010"
		});

		var home = new Folder { Id = FolderId, Name = "Home", ProfileId = ProfileId, IsDefault = true };
		home.Widgets.Add(new Widget
		{
			Id = WidgetId.ToString(),
			Type = WidgetTypeIds.ActionButton,
			PositionX = 1,
			PositionY = 0,
			Width = 1,
			Height = 1,
			Data = WidgetData
		});

		var lights = new Folder
		{
			Id = LightsFolderId, Name = "Lights", ProfileId = ProfileId, ParentId = FolderId, Order = 1
		};
		lights.Widgets.Add(new Widget
		{
			Id = LightsWidgetId.ToString(),
			Type = WidgetTypeIds.ActionButton,
			PositionX = 0,
			PositionY = 1,
			Width = 1,
			Height = 1,
			Data = WidgetData
		});

		profiles.SetFolders(ProfileId, home, lights);
		return profiles;
	}

	public static DeviceEntity Device(Guid deviceId, string providerId, string providerDeviceId)
	{
		return new DeviceEntity
		{
			Id = deviceId,
			SecretHash = string.Empty,
			Name = providerDeviceId,
			ClientType = DeviceClientType.Provider,
			ProviderId = providerId,
			ProviderDeviceId = providerDeviceId,
			LayoutReference = LayoutReference,
			StartupProfileId = ProfileId,
			CreatedAt = DateTime.UnixEpoch,
			LastSeenAt = DateTime.UnixEpoch
		};
	}
}
