using MacroDeck.Plugin.Hosting.Capabilities.Variables;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.Variables;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.Capabilities;
using MacroDeckHost.Application.Plugins.Capabilities.Mapping;
using MacroDeckHost.Tests.PluginContractTests.Harness;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
internal sealed class VariablesContractTests : CapabilityContractFixture
{
	private static readonly string[] _scenes = ["Gaming"];
	private static readonly string[] _windowStates = ["maximized", "minimized"];
	private static readonly (string, string?)[] _askedFor = [("scene", "gam"), ("scene", "broken")];

	private static DeclaredCapability Variable(string localId)
	{
		return new DeclaredCapability
		{
			Kind = CapabilityKinds.Variables, LocalId = localId,
			VersionRange = new CapabilityVersionRange { Minimum = 1, Maximum = 1 }
		};
	}

	[Test]
	public async Task Declare_registers_an_adapter_that_passes_the_capability_validator()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		var integration = await ConnectAsync([Handler(new TestVariableIntegration([variable]))],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		Assert.Multiple(() =>
		{
			Assert.That(IntegrationCapabilityValidator.Validate(integration), Is.Empty);
			Assert.That(((IVariableProvider)integration).Variables.Select(v => v.Name),
				Does.Contain("cpu_temp"));
		});
	}

	[Test]
	public async Task Every_operation_round_trips_to_the_sdk_type_the_host_contract_requires()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric, 1)
			with
			{
				Id = "cpu-temp"
			};
		var integration = await ConnectAsync([
				Handler(new TestVariableIntegration([variable],
					true,
					(_, _) => ValueTask.FromResult(VariableReading.Of(42.5))))
			],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		var provider = (IVariableProvider)integration;

		Assert.Multiple(() =>
		{
			Assert.That(provider.DeclaredVariables.Select(v => v.Name), Is.EqualTo(new[] { "cpu_temp" }));
			Assert.That(provider.Variables.Single().DecimalPlaces, Is.EqualTo(1));
			Assert.That(provider.VariablesDependOnConfiguration, Is.True);
		});

		var value = (await provider.ReadAsync("cpu-temp", CancellationToken.None)).Value;
		Assert.That(value, Is.EqualTo(42.5));
	}

	[Test]
	public async Task A_timeout_degrades_to_a_null_value_never_an_exception()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		var integration = await ConnectAsync([Handler(new TestVariableIntegration([variable], read: NeverReplies))],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		var provider = (IVariableProvider)integration;
		var getTask = provider.ReadAsync("cpu-temp", CancellationToken.None).AsTask();

		Time.Advance(ProtocolTimeouts.CapabilityInvoke);
		var reading = await getTask;

		Assert.That(reading.Value, Is.Null);
	}

	[Test]
	public async Task A_dropped_connection_degrades_to_a_null_value_never_an_exception()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		var integration = await ConnectAsync([Handler(new TestVariableIntegration([variable]))],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		Disconnect();

		var provider = (IVariableProvider)integration;
		var value = (await provider.ReadAsync("cpu-temp", CancellationToken.None)).Value;

		Assert.That(value, Is.Null);
	}

	[Test]
	public async Task Caller_cancellation_puts_capability_cancel_on_the_wire()
	{
		var stillRunning = new TaskCompletionSource<VariableReading>();
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		var integration = await ConnectAsync([
				Handler(new TestVariableIntegration([variable],
					read: (_, _) => new ValueTask<VariableReading>(stillRunning.Task)))
			],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		using var cts = new CancellationTokenSource();
		var provider = (IVariableProvider)integration;
		var getTask = provider.ReadAsync("cpu-temp", cts.Token).AsTask();

		await cts.CancelAsync();

		await Assert.CatchAsync<OperationCanceledException>(async () => await getTask);
		Assert.That(Link.SentByHost.Any(envelope => envelope.Type == MessageTypes.CapabilityCancel), Is.True);

		stillRunning.TrySetResult(VariableReading.Unavailable);
	}

	[Test]
	public async Task A_throwing_handler_yields_a_redacted_internal_error()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		await ConnectAsync([
				Handler(new TestVariableIntegration([variable],
					read: (_, _) => throw new InvalidOperationException("boom: token=abc123")))
			],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		var exception = await Assert.CatchAsync<RemoteCapabilityException>(async () =>
			await InvokeRawAsync(CapabilityKinds.Variables, "cpu-temp", CapabilityOperations.Variables.Get));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.Code, Is.EqualTo(ProtocolErrorCodes.InternalError));
			Assert.That(exception.Message, Does.Not.Contain("boom"));
			Assert.That(exception.Message, Does.Not.Contain("token=abc123"));
		});
	}

	[Test]
	public async Task An_unknown_local_id_is_unavailable_and_an_unknown_operation_is_unsupported()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		await ConnectAsync([Handler(new TestVariableIntegration([variable]))],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		var unknownLocalId = await Assert.CatchAsync<RemoteCapabilityException>(async () =>
			await InvokeRawAsync(CapabilityKinds.Variables, "nope", CapabilityOperations.Variables.Get));
		var unknownOperation = await Assert.CatchAsync<RemoteCapabilityException>(async () =>
			await InvokeRawAsync(CapabilityKinds.Variables, "cpu-temp", "rewind"));

		Assert.Multiple(() =>
		{
			Assert.That(unknownLocalId!.Code, Is.EqualTo(ProtocolErrorCodes.CapabilityUnavailable));
			Assert.That(unknownOperation!.Code, Is.EqualTo(ProtocolErrorCodes.CapabilityUnsupported));
		});
	}

	[Test]
	public async Task A_plugin_variable_with_dynamic_value_options_has_its_suggestions_reachable_through_the_host()
	{
		var scene = VariableDefinition.Eager("scene", VariableType.Text) with
		{
			Id = "scene",
			HasDynamicValueOptions = true
		};
		var plugin = new SuggestingVariableIntegration([scene],
			context => new DynamicOptionsResult
			{
				Options =
				[
					new ActionParameterOption
					{
						Value = "Gaming",
						Label = "Gaming scene",
						Metadata = new Dictionary<string, string> { ["active"] = "true" }
					}
				],
				AllowsCustomValue = false,
				CacheSeconds = 30,
				Error = context.Filter == "broken" ? "Connect to OBS first." : default
			});
		var integration = await ConnectAsync([Handler(plugin)], [Variable("scene")], [CapabilityKinds.Variables]);

		var provider = (IVariableProvider)integration;
		var declared = provider.Variables.Single();
		var suggestions = await provider.GetValueOptionsAsync(
			new VariableValueOptionsContext { LocalId = "scene", Filter = "gam" },
			CancellationToken.None);
		var failing = await provider.GetValueOptionsAsync(
			new VariableValueOptionsContext { LocalId = "scene", Filter = "broken" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(declared.HasDynamicValueOptions, Is.True);
			Assert.That(plugin.Contexts.Select(context => (context.LocalId, context.Filter)),
				Is.EqualTo(_askedFor));
			Assert.That(suggestions.Options.Select(option => option.Value), Is.EqualTo(_scenes));
			Assert.That(suggestions.Options[0].Label.Literal, Is.EqualTo("Gaming scene"));
			Assert.That(suggestions.Options[0].Metadata?["active"], Is.EqualTo("true"));
			Assert.That(suggestions.AllowsCustomValue, Is.False);
			Assert.That(suggestions.CacheSeconds, Is.EqualTo(30));
			Assert.That(suggestions.Error.IsEmpty, Is.True);
			Assert.That(failing.Error.Literal, Is.EqualTo("Connect to OBS first."));
		});
	}

	[Test]
	public async Task A_plugin_variable_with_fixed_value_options_reaches_the_host_with_them()
	{
		var windowState = VariableDefinition.Eager("window_state", VariableType.Text) with
		{
			Id = "window-state",
			ValueOptions =
			[
				new ActionParameterOption { Value = "maximized", Label = "Maximized" },
				new ActionParameterOption { Value = "minimized", Label = "Minimized" }
			],
			ValueOptionsSourceId = "host.applications"
		};
		var integration = await ConnectAsync([Handler(new TestVariableIntegration([windowState]))],
			[Variable("window-state")],
			[CapabilityKinds.Variables]);

		var declared = ((IVariableProvider)integration).Variables.Single();

		Assert.Multiple(() =>
		{
			Assert.That(declared.ValueOptions?.Select(option => option.Value),
				Is.EqualTo(_windowStates));
			Assert.That(declared.ValueOptions?[1].Label.Literal, Is.EqualTo("Minimized"));
			Assert.That(declared.ValueOptionsSourceId, Is.EqualTo("host.applications"));
			Assert.That(declared.HasDynamicValueOptions, Is.False);
		});
	}

	[Test]
	public async Task A_plugin_that_never_suggests_values_declares_none_and_answers_no_suggestions()
	{
		var variable = VariableDefinition.Eager("cpu_temp", VariableType.Numeric) with { Id = "cpu-temp" };
		var integration = await ConnectAsync([Handler(new TestVariableIntegration([variable]))],
			[Variable("cpu-temp")],
			[CapabilityKinds.Variables]);

		var provider = (IVariableProvider)integration;
		var declared = provider.Variables.Single();
		var suggestions = await provider.GetValueOptionsAsync(new VariableValueOptionsContext { LocalId = "cpu-temp" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(declared.ValueOptions, Is.Null);
			Assert.That(declared.ValueOptionsSourceId, Is.Null);
			Assert.That(declared.HasDynamicValueOptions, Is.False);
			Assert.That(suggestions.Options, Is.Empty);
			Assert.That(suggestions.AllowsCustomValue, Is.True);
		});
	}

	[Test]
	public void A_definition_from_a_plugin_built_before_value_suggestions_maps_to_none()
	{
		var dto = JsonSerializer.Deserialize<VariableDefinitionDto>(
			"""{"id":"cpu-temp","name":"cpu_temp","type":"Numeric"}""",
			PluginProtocolJson.Options)!;

		var definition = VariableCatalogMapper.ToDomain(dto);

		Assert.Multiple(() =>
		{
			Assert.That(definition.ValueOptions, Is.Null);
			Assert.That(definition.ValueOptionsSourceId, Is.Null);
			Assert.That(definition.HasDynamicValueOptions, Is.False);
		});
	}

	[Test]
	public async Task Suggestions_degrade_to_an_empty_typeable_list_when_the_plugin_is_gone()
	{
		var scene = VariableDefinition.Eager("scene", VariableType.Text) with
		{
			Id = "scene",
			HasDynamicValueOptions = true
		};
		var integration = await ConnectAsync([
				Handler(new SuggestingVariableIntegration([scene],
					_ => new DynamicOptionsResult { Options = [new ActionParameterOption { Value = "Gaming" }] }))
			],
			[Variable("scene")],
			[CapabilityKinds.Variables]);

		Disconnect();

		var suggestions = await ((IVariableProvider)integration).GetValueOptionsAsync(
			new VariableValueOptionsContext { LocalId = "scene" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(suggestions.Options, Is.Empty);
			Assert.That(suggestions.AllowsCustomValue, Is.True);
		});
	}

	private static VariablesCapabilityHandler Handler(IPluginIntegration provider)
	{
		return new VariablesCapabilityHandler([provider],
			TestMetadata.Default,
			new VariableSubscriptions(Serilog.Log.Logger),
			Serilog.Core.Logger.None);
	}

	private static async ValueTask<VariableReading> NeverReplies(string localId, CancellationToken cancellationToken)
	{
		await Task.Delay(Timeout.Infinite, cancellationToken);
		return VariableReading.Unavailable;
	}

	private sealed class SuggestingVariableIntegration(
		IReadOnlyList<VariableDefinition> variables,
		Func<VariableValueOptionsContext, DynamicOptionsResult> suggest) : IPluginIntegration, IVariableProvider
	{
		public List<VariableValueOptionsContext> Contexts { get; } = [];

		public IReadOnlyList<IActionDefinition> Actions { get; } = [];

		public IReadOnlyList<VariableDefinition> Variables { get; } = variables;

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}

		public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
		{
			return ValueTask.FromResult(VariableReading.Unavailable);
		}

		public ValueTask<DynamicOptionsResult> GetValueOptionsAsync(
			VariableValueOptionsContext context,
			CancellationToken cancellationToken = default)
		{
			Contexts.Add(context);
			return ValueTask.FromResult(suggest(context));
		}
	}
}
