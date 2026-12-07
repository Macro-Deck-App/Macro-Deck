using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Companion;
using MacroDeck.Sdk.Decks;
using MacroDeckHost.Integrations.Companion.Configuration;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Integrations.Companion.Actions;

internal sealed class CompanionTargetResolver
{
	public const string ConfigurationParameter = "configuration";
	public const string OriginTarget = "origin";
	public const string AllTarget = "all";

	private readonly Func<IReadOnlyList<CompanionRuntime>> _runtimes;
	private readonly Func<ICompanionDeviceApi?> _devices;
	private readonly Func<IDeckNavigator?> _deck;

	public CompanionTargetResolver(
		Func<IReadOnlyList<CompanionRuntime>> runtimes,
		Func<ICompanionDeviceApi?> devices,
		Func<IDeckNavigator?> deck)
	{
		_runtimes = runtimes;
		_devices = devices;
		_deck = deck;
	}

	public static ActionParameter Parameter()
	{
		return ActionParameter.DynamicChoice(ConfigurationParameter,
			AppStrings.Integrations.Companion.Params.Configuration(),
			required: true);
	}

	public DynamicOptionsResult ConfigurationOptions(CompanionRequirement requirement, bool allowAll)
	{
		var devices = _devices();
		List<ActionParameterOption> options =
		[
			new()
			{
				Value = OriginTarget,
				Label = AppStrings.Integrations.Companion.Options.PressingDevice()
			}
		];
		if (allowAll)
		{
			options.Add(new ActionParameterOption
			{
				Value = AllTarget,
				Label = AppStrings.Integrations.Companion.Options.AllDevices()
			});
		}

		options.AddRange(_runtimes()
			.Where(runtime => devices?.FindDevice(runtime.Id)?.State is not { } state || requirement.IsMetBy(state))
			.Select(runtime => new ActionParameterOption
			{
				Value = runtime.Id.ToString("D"),
				Label = runtime.Title
			}));
		return new DynamicOptionsResult
		{
			Options = options,
			CacheSeconds = 0
		};
	}

	public bool TryResolveTarget(ActionExecutionContext context, out CompanionTarget target, out ActionResult error)
	{
		target = default;
		error = null!;
		if (!context.Parameters.TryGetValue(ConfigurationParameter, out var raw) || raw is not string text)
		{
			error = InvalidParameter();
			return false;
		}

		switch (text)
		{
			case AllTarget:
				target = new CompanionTarget([.. _runtimes().Select(runtime => runtime.Id)], true);
				return true;
			case OriginTarget when PressingDevice(context.OriginClientId) is { } pressing:
				target = new CompanionTarget([pressing], false);
				return true;
			case OriginTarget:
				error = ActionResult.Failed(ActionErrorCodes.Unavailable,
					AppStrings.Integrations.Companion.Errors.NoPressingDevice());
				return false;
		}

		if (!Guid.TryParseExact(text, "D", out var deviceId))
		{
			error = InvalidParameter();
			return false;
		}

		if (!HasConfiguration(deviceId))
		{
			error = ConfigurationNotFound();
			return false;
		}

		target = new CompanionTarget([deviceId], false);
		return true;
	}

	public async Task<(ICompanionDeviceApi? Devices, ActionResult? Error)> ConnectAsync(
		Guid deviceId,
		CancellationToken cancellationToken)
	{
		if (_devices() is not { } devices || !await devices.WaitForDeviceAsync(deviceId, cancellationToken))
		{
			return (null, NotConnected());
		}

		return HasConfiguration(deviceId) ? (devices, null) : (null, ConfigurationNotFound());
	}

	public ICompanionDeviceApi? Devices()
	{
		return _devices();
	}

	private Guid? PressingDevice(string? originClientId)
	{
		if (string.IsNullOrEmpty(originClientId) || _deck() is not { } deck)
		{
			return null;
		}

		var client = deck.GetClients()
			.FirstOrDefault(candidate => string.Equals(candidate.ClientId, originClientId, StringComparison.Ordinal));
		return Guid.TryParse(client?.DeviceId, out var deviceId) && HasConfiguration(deviceId) ? deviceId : null;
	}

	private bool HasConfiguration(Guid deviceId)
	{
		return _runtimes().Any(runtime => runtime.Id == deviceId);
	}

	private static ActionResult ConfigurationNotFound()
	{
		return ActionResult.Failed(ActionErrorCodes.NotFound,
			AppStrings.Integrations.Companion.Errors.ConfigurationNotFound());
	}

	public static ActionResult InvalidParameter()
	{
		return ActionResult.Failed(ActionErrorCodes.InvalidParameter, AppStrings.Errors.Actions.InvalidParameter());
	}

	public static ActionResult NotConnected()
	{
		return ActionResult.Failed(ActionErrorCodes.NotConnected,
			AppStrings.Integrations.Companion.Errors.NotConnected());
	}
}

internal readonly record struct CompanionTarget(IReadOnlyList<Guid> DeviceIds, bool IsEveryDevice);
