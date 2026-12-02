using MacroDeck.Localization;
using MacroDeck.Plugin.Hosting.Capabilities;
using MacroDeck.Plugin.Hosting.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Tests.PluginContractTests.Harness;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
internal sealed class PlatformRestrictedActionsContractTests : CapabilityContractFixture
{
	private static readonly MacroDeckPlatform _elsewhere
		= MacroDeckPlatform.All & ~MacroDeckIntegrationAttribute.Current;

	[Test]
	public async Task An_action_restricted_to_another_platform_is_not_offered_after_connecting()
	{
		var plugin = new ChangingActionsIntegration(new PlatformAction("here", MacroDeckPlatform.All),
			new PlatformAction("elsewhere", _elsewhere));

		await ConnectAsTheSdkDeclaresAsync([new ActionsCapabilityHandler([plugin])]);

		Assert.That(OfferedActionIds(), Is.EqualTo(new[] { "here" }));
	}

	[Test]
	public async Task An_action_restricted_to_another_platform_is_not_offered_after_the_list_changes()
	{
		var plugin = new ChangingActionsIntegration(new PlatformAction("here", MacroDeckPlatform.All));
		await ConnectAsTheSdkDeclaresAsync([new ActionsCapabilityHandler([plugin])]);

		plugin.Add(new PlatformAction("here-late", MacroDeckPlatform.All));
		plugin.Add(new PlatformAction("elsewhere-late", _elsewhere));
		await AnnounceAsync();

		Assert.That(OfferedActionIds(), Is.EqualTo(new[] { "here", "here-late" }));
	}

	[Test]
	public async Task Every_offered_action_runs()
	{
		var plugin = new ChangingActionsIntegration(new PlatformAction("here", MacroDeckPlatform.All),
			new PlatformAction("elsewhere", _elsewhere));
		await ConnectAsTheSdkDeclaresAsync([new ActionsCapabilityHandler([plugin])]);
		plugin.Add(new PlatformAction("elsewhere-late", _elsewhere));
		plugin.Add(new PlatformAction("here-late", MacroDeckPlatform.All));
		await AnnounceAsync();

		var results = new List<ActionResultStatus>();
		foreach (var action in Integration().Actions)
		{
			var result = await action.CreateExecutor()
				.ExecuteAsync(new ActionExecutionContext { Parameters = new Dictionary<string, object>() });
			results.Add(result.Status);
		}

		Assert.That(results, Has.Count.EqualTo(2).And.All.EqualTo(ActionResultStatus.Succeeded));
	}

	[Test]
	public async Task A_plugin_built_on_an_sdk_that_describes_every_action_still_registers_and_runs()
	{
		var plugin = new ChangingActionsIntegration(new PlatformAction("here", MacroDeckPlatform.All),
			new PlatformAction("elsewhere", _elsewhere));

		await ConnectAsTheSdkDeclaresAsync([new UnfilteredDescribeActionsHandler(plugin)]);

		var here = Integration().Actions.Single(action => action.Id == "here");
		var result = await here.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext { Parameters = new Dictionary<string, object>() });

		Assert.Multiple(() =>
		{
			Assert.That(OfferedActionIds(), Is.EqualTo(new[] { "here", "elsewhere" }));
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
		});
	}

	private IIntegration Integration()
	{
		return IntegrationRegistry.Integrations.Single(integration
			=> string.Equals(integration.Id, PluginId, StringComparison.Ordinal));
	}

	private List<string> OfferedActionIds()
	{
		return [.. Integration().Actions.Select(action => action.Id)];
	}

	private async Task AnnounceAsync()
	{
		var handled = Link.StateUpdatesHandled;
		await SendStateUpdateFromPluginAsync(CapabilityKinds.Actions);
		await WaitForAsync(() => Link.StateUpdatesHandled > handled, "the host never received the state.update");
		await Link.LastStateUpdate;
	}

	private sealed class ChangingActionsIntegration(params IActionDefinition[] actions) : IPluginIntegration
	{
		private readonly List<IActionDefinition> _actions = [.. actions];

		public IReadOnlyList<IActionDefinition> Actions => [.. _actions];

		public void Add(IActionDefinition action)
		{
			_actions.Add(action);
		}

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class PlatformAction(string id, MacroDeckPlatform platforms) : IActionDefinition
	{
		public string Id => id;

		public LocalizedText Name => id;

		public LocalizedText Description => string.Empty;

		public IReadOnlyList<ActionParameter> Parameters => [];

		public MacroDeckPlatform Platforms => platforms;

		public IActionExecutor CreateExecutor()
		{
			return new Executor();
		}

		private sealed class Executor : IActionExecutor
		{
			public Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
			{
				return ActionResult.SucceededTask;
			}
		}
	}

	// Declares and runs like the SDK, but answers describe with every action, as SDK releases up to
	// 3.1.0-beta.5 did.
	private sealed class UnfilteredDescribeActionsHandler(IPluginIntegration plugin) : ICapabilityHandler
	{
		private readonly ActionsCapabilityHandler _inner = new([plugin]);

		public string Kind => CapabilityKinds.Actions;

		public IReadOnlyList<DeclaredCapability> DeclareCapabilities()
		{
			return _inner.DeclareCapabilities();
		}

		public Task<CapabilityInvocationResult> InvokeAsync(
			CapabilityInvocation invocation,
			CancellationToken cancellationToken)
		{
			if (!string.Equals(invocation.Operation, CapabilityOperations.Actions.Describe, StringComparison.Ordinal))
			{
				return _inner.InvokeAsync(invocation, cancellationToken);
			}

			return Task.FromResult(CapabilityInvocationResult.Ok(new ActionCatalogPayload
			{
				Actions =
				[
					.. plugin.Actions.Select(action => new ActionDescriptorDto
					{
						LocalId = action.Id, Name = action.Name, Description = action.Description, Parameters = []
					})
				]
			}));
		}
	}
}
