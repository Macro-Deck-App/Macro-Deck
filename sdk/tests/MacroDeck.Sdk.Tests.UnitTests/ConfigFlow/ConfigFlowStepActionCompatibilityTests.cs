using MacroDeck.Sdk.ConfigFlow;

namespace MacroDeck.Sdk.Tests.UnitTests.ConfigFlow;

[TestFixture]
public class ConfigFlowStepActionCompatibilityTests
{
	[Test]
	public async Task A_flow_written_before_step_actions_existed_still_builds_and_offers_no_actions()
	{
		IConfigFlow flow = new StartAndSubmitOnly();

		var start = await flow.StartAsync(null!, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(start.NextStep!.Actions, Is.Empty);
			Assert.ThrowsAsync<NotSupportedException>(() => flow.RunActionAsync("step",
				"rescan",
				new Dictionary<string, object?>(),
				null!,
				CancellationToken.None));
		});
	}

	private sealed class StartAndSubmitOnly : IConfigFlow
	{
		public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
		{
			return Task.FromResult(ConfigFlowResult.Step(new ConfigFlowStep { StepId = "step", Fields = [] }));
		}

		public Task<ConfigFlowResult> SubmitAsync(
			string stepId,
			IReadOnlyDictionary<string, object?> input,
			IConfigFlowContext context,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(ConfigFlowResult.Complete("Done"));
		}
	}
}
