using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Companion;

namespace MacroDeckHost.Integrations.Companion.Actions;

internal sealed class CompanionAction : IDynamicOptionsActionDefinition
{
	private readonly CompanionTargetResolver _resolver;
	private readonly Func<IReadOnlyDictionary<string, object>, CompanionDeviceCommand?> _command;
	private readonly CompanionRequirement _requirement;

	public CompanionAction(
		string id,
		LocalizedText name,
		LocalizedText description,
		IReadOnlyList<ActionParameter> parameters,
		CompanionTargetResolver resolver,
		Func<IReadOnlyDictionary<string, object>, CompanionDeviceCommand?> command,
		CompanionRequirement requirement)
	{
		Id = id;
		Name = name;
		Description = description;
		Parameters = [CompanionTargetResolver.Parameter(), .. parameters];
		_resolver = resolver;
		_command = command;
		_requirement = requirement;
	}

	public string Id { get; }

	public LocalizedText Name { get; }

	public LocalizedText Description { get; }

	public IReadOnlyList<ActionParameter> Parameters { get; }

	public IActionExecutor CreateExecutor()
	{
		return new Executor(_resolver, _command, _requirement);
	}

	public Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(_resolver.ConfigurationOptions(_requirement, true));
	}

	private sealed class Executor : IActionExecutor
	{
		private readonly CompanionTargetResolver _resolver;
		private readonly Func<IReadOnlyDictionary<string, object>, CompanionDeviceCommand?> _command;
		private readonly CompanionRequirement _requirement;

		public Executor(
			CompanionTargetResolver resolver,
			Func<IReadOnlyDictionary<string, object>, CompanionDeviceCommand?> command,
			CompanionRequirement requirement)
		{
			_resolver = resolver;
			_command = command;
			_requirement = requirement;
		}

		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			if (!_resolver.TryResolveTarget(context, out var target, out var error))
			{
				return error;
			}

			if (_command(context.Parameters) is not { } command)
			{
				return CompanionTargetResolver.InvalidParameter();
			}

			return target.IsEveryDevice
				? await RunOnEveryDeviceAsync(target.DeviceIds, command, context.CancellationToken)
				: await RunOnDeviceAsync(target.DeviceIds[0], command, context.CancellationToken);
		}

		private async Task<ActionResult> RunOnDeviceAsync(
			Guid deviceId,
			CompanionDeviceCommand command,
			CancellationToken cancellationToken)
		{
			var (devices, notConnected) = await _resolver.ConnectAsync(deviceId, cancellationToken);
			return devices is null
				? notConnected!
				: await RunAsync(devices, deviceId, command, cancellationToken);
		}

		private async Task<ActionResult> RunOnEveryDeviceAsync(
			IReadOnlyList<Guid> deviceIds,
			CompanionDeviceCommand command,
			CancellationToken cancellationToken)
		{
			if (_resolver.Devices() is not { } devices)
			{
				return CompanionTargetResolver.NotConnected();
			}

			var connected = deviceIds
				.Select(deviceId => (Id: deviceId, devices.FindDevice(deviceId)?.State))
				.Where(device => device.State is not null)
				.ToList();
			if (connected.Count == 0)
			{
				return CompanionTargetResolver.NotConnected();
			}

			var capable = connected.Where(device => _requirement.IsMetBy(device.State!)).ToList();
			if (capable.Count == 0)
			{
				return CompanionCapabilities.NotSupported();
			}

			var results = await Task.WhenAll(capable.Select(device
				=> RunAsync(devices, device.Id, command, cancellationToken)));
			var failures = results.Where(result => result.Status == ActionResultStatus.Failed).ToList();
			return failures.FirstOrDefault(failure => !CannotRunNow(failure))
				?? (failures.Count < results.Length ? ActionResult.Success() : failures[0]);
		}

		private static bool CannotRunNow(ActionResult failure)
		{
			return failure.ErrorCode is ActionErrorCodes.Unavailable or ActionErrorCodes.NotConnected;
		}

		private async Task<ActionResult> RunAsync(
			ICompanionDeviceApi devices,
			Guid deviceId,
			CompanionDeviceCommand command,
			CancellationToken cancellationToken)
		{
			if (devices.FindDevice(deviceId)?.State is not { } state)
			{
				return CompanionTargetResolver.NotConnected();
			}

			if (_requirement.AppOnly && !_requirement.IsMetBy(state))
			{
				return CompanionCapabilities.NotSupported();
			}

			if (_requirement.Capability is { } capability)
			{
				var (unavailable, prompt, awaitResult) = CompanionCapabilities.Require(devices, deviceId, capability);
				if (unavailable is not null)
				{
					return unavailable;
				}

				if (awaitResult)
				{
					var result = await devices.RequestAsync(deviceId, command, cancellationToken);
					return result.Failure is { } failure
						? CompanionCapabilities.Failed(failure, capability, prompt)
						: ActionResult.Success();
				}
			}

			return await devices.SendAsync(deviceId, command, cancellationToken)
				? ActionResult.Success()
				: CompanionTargetResolver.NotConnected();
		}
	}
}
