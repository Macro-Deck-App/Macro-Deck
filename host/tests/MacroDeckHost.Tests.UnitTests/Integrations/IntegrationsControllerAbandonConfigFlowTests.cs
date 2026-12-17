using System.Text.Json;
using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Integrations.ConfigFlow;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Tests.UnitTests.Integrations;

[TestFixture]
internal sealed class IntegrationsControllerAbandonConfigFlowTests
{
	private const string IntegrationId = "com.example.plugin";

	private RecordingConfigFlowManager _flows = null!;
	private IntegrationsController _controller = null!;

	[SetUp]
	public void SetUp()
	{
		_flows = new RecordingConfigFlowManager();
		_controller = new IntegrationsController(null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			null!,
			_flows);
	}

	[Test]
	public async Task Abandoning_a_flow_of_the_named_integration_ends_it()
	{
		var flowId = _flows.Open(IntegrationId);

		var response = await _controller.AbandonConfigFlow(IntegrationId, flowId, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response, Is.InstanceOf<NoContentResult>());
			Assert.That(_flows.Abandoned, Is.EqualTo(new[] { flowId }));
		});
	}

	[Test]
	public async Task A_flow_of_another_integration_is_left_running()
	{
		var flowId = _flows.Open("com.example.other");

		var response = await _controller.AbandonConfigFlow(IntegrationId, flowId, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response, Is.InstanceOf<NoContentResult>());
			Assert.That(_flows.Abandoned, Is.Empty);
		});
	}

	[Test]
	public async Task An_unknown_flow_is_answered_like_an_abandoned_one()
	{
		_flows.Open(IntegrationId);

		var response = await _controller.AbandonConfigFlow(IntegrationId, Guid.NewGuid(), CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response, Is.InstanceOf<NoContentResult>());
			Assert.That(_flows.Abandoned, Is.Empty);
		});
	}

	private sealed class RecordingConfigFlowManager : IConfigFlowManager
	{
		private readonly Dictionary<Guid, string> _open = [];

		public List<Guid> Abandoned { get; } = [];

		public Guid Open(string integrationId)
		{
			var flowId = Guid.NewGuid();
			_open[flowId] = integrationId;
			return flowId;
		}

		public bool TryGetActiveFlow(Guid flowId, out ConfigFlowActiveFlowInfo? info)
		{
			info = _open.TryGetValue(flowId, out var integrationId)
				? new ConfigFlowActiveFlowInfo(integrationId, null!)
				: null;
			return info is not null;
		}

		public Task AbandonAsync(Guid flowId, CancellationToken cancellationToken)
		{
			Abandoned.Add(flowId);
			_open.Remove(flowId);
			return Task.CompletedTask;
		}

		public Task<ConfigFlowStartOutcome> StartAsync(string integrationId, CancellationToken cancellationToken)
		{
			throw new NotSupportedException();
		}

		public Task<ConfigFlowStartOutcome> StartAsync(
			string integrationId,
			string? title,
			Guid? entryId,
			CancellationToken cancellationToken)
		{
			throw new NotSupportedException();
		}

		public Task<ConfigFlowSubmitOutcome> SubmitAsync(
			Guid flowId,
			string stepId,
			IReadOnlyDictionary<string, JsonElement> values,
			CancellationToken cancellationToken)
		{
			throw new NotSupportedException();
		}

		public Task<ConfigFlowSubmitOutcome> SubmitAsync(
			Guid flowId,
			string stepId,
			IReadOnlyDictionary<string, JsonElement> values,
			IReadOnlyCollection<string> clearedSecretFields,
			int? stepIndex,
			CancellationToken cancellationToken)
		{
			throw new NotSupportedException();
		}
	}
}
