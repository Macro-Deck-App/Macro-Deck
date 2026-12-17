using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Sdk;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeck.Plugin.Hosting.Capabilities.AiAgents;

internal sealed class AiAgentCapabilityHandler : ICapabilityHandler, IDisposable
{
	private static readonly CapabilityVersionRange _version = new() { Minimum = 1, Maximum = 1 };

	private static readonly TimeSpan _coalesceWindow = TimeSpan.FromMilliseconds(250);

	private readonly HashSet<string> _answering = new(StringComparer.Ordinal);
	private readonly IPluginCatalogNotifier? _catalogNotifier;
	private readonly Lock _gate = new();
	private readonly PluginMetadata _metadata;
	private readonly Dictionary<string, ITimer> _pending = new(StringComparer.Ordinal);
	private readonly IReadOnlyList<IAiAgentProvider> _providers;
	private readonly TimeProvider _time;
	private bool _disposed;

	private IReadOnlyDictionary<string, IAiAgentInteractionProvider> _requestOwners =
		new Dictionary<string, IAiAgentInteractionProvider>();

	private IReadOnlyDictionary<string, IAiAgentSessionProvider> _sessionOwners =
		new Dictionary<string, IAiAgentSessionProvider>();

	public AiAgentCapabilityHandler(
		IEnumerable<IPluginIntegration> integrations,
		PluginMetadata metadata,
		IPluginCatalogNotifier? catalogNotifier = null,
		TimeProvider? timeProvider = null)
	{
		_providers = [.. integrations.OfType<IAiAgentProvider>()];
		_metadata = metadata;
		_catalogNotifier = catalogNotifier;
		_time = timeProvider ?? TimeProvider.System;

		foreach (var provider in _providers)
		{
			provider.Changed += OnProviderChanged;
		}
	}

	public string Kind => CapabilityKinds.AiAgentProvider;

	public IReadOnlyList<DeclaredCapability> DeclareCapabilities()
	{
		return _providers.Count == 0
			? []
			:
			[
				new DeclaredCapability
				{
					Kind = CapabilityKinds.AiAgentProvider,
					LocalId = ProviderCapabilityId.LocalId,
					VersionRange = _version
				}
			];
	}

	public async Task<CapabilityInvocationResult> InvokeAsync(
		CapabilityInvocation invocation,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(invocation);

		if (string.Equals(invocation.Operation,
			CapabilityOperations.AiAgentProvider.Describe,
			StringComparison.Ordinal))
		{
			return Describe();
		}

		if (!string.Equals(invocation.LocalId, ProviderCapabilityId.LocalId, StringComparison.Ordinal))
		{
			return CapabilityInvocationResult.Failed(ProtocolErrorCodes.CapabilityUnavailable,
				$"No AI agent provider '{invocation.LocalId}' is registered in this plugin.");
		}

		return invocation.Operation switch
		{
			CapabilityOperations.AiAgentProvider.Sessions when Has<IAiAgentSessionProvider>() =>
				await SessionsAsync(cancellationToken).ConfigureAwait(false),
			CapabilityOperations.AiAgentProvider.Requests when Has<IAiAgentInteractionProvider>() =>
				await RequestsAsync(cancellationToken).ConfigureAwait(false),
			CapabilityOperations.AiAgentProvider.Usage when Has<IAiAgentUsageProvider>() =>
				await UsageAsync(cancellationToken).ConfigureAwait(false),
			CapabilityOperations.AiAgentProvider.Respond when Has<IAiAgentInteractionProvider>() =>
				await RespondAsync(invocation, cancellationToken).ConfigureAwait(false),
			CapabilityOperations.AiAgentProvider.Prompt when Has<IAiAgentSessionControlProvider>() =>
				await PromptAsync(invocation, cancellationToken).ConfigureAwait(false),
			CapabilityOperations.AiAgentProvider.Control when Has<IAiAgentSessionControlProvider>() =>
				await ControlAsync(invocation, cancellationToken).ConfigureAwait(false),
			_ => CapabilityInvocationResult.Failed(ProtocolErrorCodes.CapabilityUnsupported,
				$"This AI agent provider does not support '{invocation.Operation}'.")
		};
	}

	public void Dispose()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;

			foreach (var provider in _providers)
			{
				provider.Changed -= OnProviderChanged;
			}

			foreach (var timer in _pending.Values)
			{
				timer.Dispose();
			}

			_pending.Clear();
		}
	}

	private CapabilityInvocationResult Describe()
	{
		List<string> features = [];

		if (Has<IAiAgentSessionProvider>())
		{
			features.Add(AiAgentFeatures.Sessions);
		}

		if (Has<IAiAgentSessionControlProvider>())
		{
			features.Add(AiAgentFeatures.SessionControl);
		}

		if (Has<IAiAgentInteractionProvider>())
		{
			features.Add(AiAgentFeatures.Interactions);
		}

		if (Has<IAiAgentUsageProvider>())
		{
			features.Add(AiAgentFeatures.Usage);
		}

		return CapabilityInvocationResult.Ok(new AiAgentDescribePayload
		{
			ProviderName = _providers.Select(p => p.ProviderName).FirstOrDefault(name => !string.IsNullOrEmpty(name))
				?? _metadata.Name,
			AccentColor = _providers.Select(p => p.AccentColor)
				.FirstOrDefault(color => color is { Length: > 0 and <= ProtocolLimits.MaxAiAgentNameLength }),
			Features = features
		});
	}

	private async Task<CapabilityInvocationResult> SessionsAsync(CancellationToken cancellationToken)
	{
		var owned = await ReadAsync(_providers.OfType<IAiAgentSessionProvider>(),
				(provider, token) => provider.GetSessionsAsync(token),
				session => session.Id,
				cancellationToken)
			.ConfigureAwait(false);
		Volatile.Write(ref _sessionOwners, Owners(owned, session => session.Id));

		return CapabilityInvocationResult.Ok(AiAgentDescriptorMapper.ToSessionsResult([
			.. owned.Select(entry => (entry.Item, entry.Provider is IAiAgentSessionControlProvider))
		]));
	}

	private async Task<CapabilityInvocationResult> RequestsAsync(CancellationToken cancellationToken)
	{
		var owned = await ReadAsync(_providers.OfType<IAiAgentInteractionProvider>(),
				(provider, token) => provider.GetPendingRequestsAsync(token),
				request => request.Id,
				cancellationToken)
			.ConfigureAwait(false);
		Volatile.Write(ref _requestOwners, Owners(owned, request => request.Id));

		return CapabilityInvocationResult.Ok(
			AiAgentDescriptorMapper.ToRequestsResult([.. owned.Select(entry => entry.Item)]));
	}

	private async Task<CapabilityInvocationResult> UsageAsync(CancellationToken cancellationToken)
	{
		var owned = await ReadAsync(_providers.OfType<IAiAgentUsageProvider>(),
				(provider, token) => provider.GetUsageAsync(token),
				account => account.Id,
				cancellationToken)
			.ConfigureAwait(false);

		return CapabilityInvocationResult.Ok(
			AiAgentDescriptorMapper.ToUsageResult([.. owned.Select(entry => entry.Item)]));
	}

	private async Task<CapabilityInvocationResult> RespondAsync(
		CapabilityInvocation invocation,
		CancellationToken cancellationToken)
	{
		if (!TryRead<AiAgentRespondArguments>(invocation, out var arguments, out var failure))
		{
			return failure;
		}

		if (!TryParseName<AiAgentResponseKind>(arguments.Kind, out var kind)
			|| kind == AiAgentResponseKind.Unknown
			|| arguments.Text is { Length: > ProtocolLimits.MaxAiAgentInputLength })
		{
			return CapabilityInvocationResult.Failed(ProtocolErrorCodes.InvalidPayload,
				"The answer to the request is not valid.");
		}

		if (!Volatile.Read(ref _requestOwners).TryGetValue(arguments.RequestId, out var provider))
		{
			return CapabilityInvocationResult.Ok(AiAgentDescriptorMapper.ToDto(AiAgentCommandResult.Rejected()));
		}

		lock (_gate)
		{
			if (!_answering.Add(arguments.RequestId))
			{
				return CapabilityInvocationResult.Failed(ProtocolErrorCodes.InternalError,
					"An answer to this request is still being delivered.");
			}
		}

		try
		{
			var result = await provider.RespondAsync(new AiAgentResponse
					{
						RequestId = arguments.RequestId,
						Kind = kind,
						SelectedOptionIds = arguments.SelectedOptionIds ?? [],
						Text = arguments.Text
					},
					cancellationToken)
				.ConfigureAwait(false);
			return CapabilityInvocationResult.Ok(AiAgentDescriptorMapper.ToDto(result));
		}
		finally
		{
			lock (_gate)
			{
				_answering.Remove(arguments.RequestId);
			}
		}
	}

	private async Task<CapabilityInvocationResult> PromptAsync(
		CapabilityInvocation invocation,
		CancellationToken cancellationToken)
	{
		if (!TryRead<AiAgentPromptArguments>(invocation, out var arguments, out var failure))
		{
			return failure;
		}

		if (string.IsNullOrWhiteSpace(arguments.Prompt)
			|| arguments.Prompt.Length > ProtocolLimits.MaxAiAgentInputLength)
		{
			return CapabilityInvocationResult.Failed(ProtocolErrorCodes.InvalidPayload, "The prompt is not valid.");
		}

		var result = FindControllable(arguments.SessionId) is { } provider
			? await provider.SendPromptAsync(arguments.SessionId, arguments.Prompt, cancellationToken)
				.ConfigureAwait(false)
			: AiAgentCommandResult.Rejected();
		return CapabilityInvocationResult.Ok(AiAgentDescriptorMapper.ToDto(result));
	}

	private async Task<CapabilityInvocationResult> ControlAsync(
		CapabilityInvocation invocation,
		CancellationToken cancellationToken)
	{
		if (!TryRead<AiAgentControlArguments>(invocation, out var arguments, out var failure))
		{
			return failure;
		}

		if (!TryParseName<AiAgentSessionControl>(arguments.Control, out var control))
		{
			return CapabilityInvocationResult.Failed(ProtocolErrorCodes.InvalidPayload,
				$"The session control '{arguments.Control}' does not exist.");
		}

		var result = FindControllable(arguments.SessionId) is { } provider
			? await provider.ControlSessionAsync(arguments.SessionId, control, cancellationToken)
				.ConfigureAwait(false)
			: AiAgentCommandResult.Rejected();
		return CapabilityInvocationResult.Ok(AiAgentDescriptorMapper.ToDto(result));
	}

	private IAiAgentSessionControlProvider? FindControllable(string sessionId)
	{
		return Volatile.Read(ref _sessionOwners).GetValueOrDefault(sessionId) as IAiAgentSessionControlProvider;
	}

	private bool Has<TProvider>()
		where TProvider : IAiAgentProvider
	{
		return _providers.OfType<TProvider>().Any();
	}

	private static async Task<IReadOnlyList<(TProvider Provider, TItem Item)>> ReadAsync<TProvider, TItem>(
		IEnumerable<TProvider> providers,
		Func<TProvider, CancellationToken, Task<IReadOnlyList<TItem>>> read,
		Func<TItem, string> id,
		CancellationToken cancellationToken)
	{
		var reads = providers
			.Select(async provider => (provider, items: await read(provider, cancellationToken).ConfigureAwait(false)));
		var results = await Task.WhenAll(reads).ConfigureAwait(false);

		return
		[
			.. results.SelectMany(result => result.items.Select(item => (result.provider, item)))
				.DistinctBy(entry => id(entry.item), StringComparer.Ordinal)
		];
	}

	private static Dictionary<string, TProvider> Owners<TProvider, TItem>(
		IEnumerable<(TProvider Provider, TItem Item)> owned,
		Func<TItem, string> id)
	{
		return owned.ToDictionary(entry => id(entry.Item), entry => entry.Provider, StringComparer.Ordinal);
	}

	private static bool TryRead<TArguments>(
		CapabilityInvocation invocation,
		[NotNullWhen(true)] out TArguments? arguments,
		[NotNullWhen(false)] out CapabilityInvocationResult? failure)
		where TArguments : class
	{
		arguments = invocation.Arguments?.Deserialize<TArguments>(PluginProtocolJson.Options);
		failure = arguments is null
			? CapabilityInvocationResult.Failed(ProtocolErrorCodes.InvalidPayload,
				$"The {invocation.Operation} operation requires arguments.")
			: null;
		return arguments is not null;
	}

	private static bool TryParseName<TEnum>(string? name, out TEnum value)
		where TEnum : struct, Enum
	{
		return Enum.TryParse(name, out value)
			&& string.Equals(value.ToString(), name, StringComparison.Ordinal)
			&& Enum.IsDefined(value);
	}

	private void OnProviderChanged(object? sender, AiAgentChangedEventArgs e)
	{
		var section = e?.Section switch
		{
			AiAgentDataSection.Sessions => AiAgentSections.Sessions,
			AiAgentDataSection.Requests => AiAgentSections.Requests,
			AiAgentDataSection.Usage => AiAgentSections.Usage,
			_ => string.Empty
		};

		lock (_gate)
		{
			if (!_disposed && !_pending.ContainsKey(section))
			{
				_pending[section] = _time.CreateTimer(_ => Flush(section),
					null,
					_coalesceWindow,
					Timeout.InfiniteTimeSpan);
			}
		}
	}

	private void Flush(string section)
	{
		ITimer? timer;

		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			_pending.Remove(section, out timer);
		}

		timer?.Dispose();
		_catalogNotifier?.CatalogChanged(CapabilityKinds.AiAgentProvider,
			section.Length == 0 ? null : section,
			section.Length == 0 ? "AI agent data changed" : $"AI agent {section} changed");
	}
}
