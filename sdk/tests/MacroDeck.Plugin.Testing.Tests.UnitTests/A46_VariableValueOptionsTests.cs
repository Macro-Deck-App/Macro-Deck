using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A46VariableValueOptionsTests
{
	private static readonly string[] _scenes = ["Gaming"];

	[Test]
	public async Task A_test_asks_a_variable_for_its_suggestions_and_gets_the_provider_answer()
	{
		var integration = new SceneIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));

		var outcome = await harness.Variables.GetValueOptionsAsync("scene", "gam");
		var result = outcome.DataAs<DynamicOptionsResultDto>();

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Succeeded, Is.True);
			Assert.That(integration.LastContext?.LocalId, Is.EqualTo("scene"));
			Assert.That(integration.LastContext?.Filter, Is.EqualTo("gam"));
			Assert.That(result!.Options.Select(option => option.Value), Is.EqualTo(_scenes));
			Assert.That(result.Options[0].Label?.Literal, Is.EqualTo("Gaming scene"));
			Assert.That(result.AllowsCustomValue, Is.True);
		});
	}

	[Test]
	public async Task A_test_that_passes_no_filter_reaches_the_provider_with_none()
	{
		var integration = new SceneIntegration();
		await using var harness = PluginTestHarness.Create(builder => builder.RegisterIntegration(_ => integration));

		var outcome = await harness.Variables.GetValueOptionsAsync("scene");

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Succeeded, Is.True);
			Assert.That(integration.LastContext?.Filter, Is.Null);
		});
	}

	private sealed class SceneIntegration : IPluginIntegration, IVariableProvider
	{
		public VariableValueOptionsContext? LastContext { get; private set; }

		public IReadOnlyList<IActionDefinition> Actions { get; } = [];

		public IReadOnlyList<VariableDefinition> Variables { get; } =
		[
			VariableDefinition.Eager("scene", VariableType.Text) with { Id = "scene", HasDynamicValueOptions = true }
		];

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
			return ValueTask.FromResult(VariableReading.Of("Gaming"));
		}

		public ValueTask<DynamicOptionsResult> GetValueOptionsAsync(
			VariableValueOptionsContext context,
			CancellationToken cancellationToken = default)
		{
			LastContext = context;
			return ValueTask.FromResult(new DynamicOptionsResult
			{
				Options = [new ActionParameterOption { Value = "Gaming", Label = "Gaming scene" }],
				AllowsCustomValue = true
			});
		}
	}
}
