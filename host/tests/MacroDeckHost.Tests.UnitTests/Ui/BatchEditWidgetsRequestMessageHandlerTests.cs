using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Ui;

[TestFixture]
public class BatchEditWidgetsRequestMessageHandlerTests
{
	private static readonly Guid _edited = Guid.NewGuid();
	private static readonly Guid _other = Guid.NewGuid();

	[Test]
	public async Task A_request_hands_the_service_the_edited_widget_the_selection_and_both_drafts()
	{
		var service = new RecordingService(new WidgetBatchEditResult(WidgetBatchEditOutcome.Applied, false));

		var response = await Handle(service);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(response.Skipped, Is.False);
			Assert.That(response.Error, Is.Null);
			Assert.That(service.EditedWidgetId, Is.EqualTo(_edited));
			Assert.That(service.WidgetIds, Is.EqualTo(new[] { _edited, _other }));
			Assert.That(service.BaselineData, Is.EqualTo("""{"label":"Before"}"""));
			Assert.That(service.EditedData, Is.EqualTo("""{"label":"After"}"""));
		});
	}

	[Test]
	public async Task A_change_that_could_not_reach_every_widget_succeeds_and_says_so()
	{
		var service = new RecordingService(new WidgetBatchEditResult(WidgetBatchEditOutcome.Applied, true));

		var response = await Handle(service);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(response.Skipped, Is.True);
		});
	}

	[Test]
	public async Task Nothing_to_apply_is_a_success()
	{
		var service = new RecordingService(new WidgetBatchEditResult(WidgetBatchEditOutcome.NothingToApply, false));

		var response = await Handle(service);

		Assert.That(response.Success, Is.True);
	}

	[TestCase(WidgetBatchEditOutcome.WidgetNotFound, "NOT_FOUND")]
	[TestCase(WidgetBatchEditOutcome.MixedTypes, "VALIDATION_ERROR")]
	[TestCase(WidgetBatchEditOutcome.InvalidData, "VALIDATION_ERROR")]
	[TestCase(WidgetBatchEditOutcome.Rejected, "VALIDATION_ERROR")]
	public async Task A_refused_batch_fails_with_a_message_the_user_can_read(
		WidgetBatchEditOutcome outcome,
		string code)
	{
		var service = new RecordingService(new WidgetBatchEditResult(outcome, false));

		var response = await Handle(service);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.False);
			Assert.That(response.Error!.Code, Is.EqualTo(code));
			Assert.That(TestLocalization.Resolve(response.Error!.Message), Is.Not.Empty);
		});
	}

	[Test]
	public async Task A_failed_write_fails_the_request()
	{
		var service = new RecordingService(new WidgetBatchEditResult(WidgetBatchEditOutcome.WriteFailed, false));

		var response = await Handle(service);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.False);
			Assert.That(response.Error!.Code, Is.EqualTo("INTERNAL_ERROR"));
		});
	}

	[TestCase("not-a-guid", null)]
	[TestCase(null, "not-a-guid")]
	public async Task A_malformed_id_is_refused_before_anything_is_written(string? editedId, string? selectedId)
	{
		var service = new RecordingService(new WidgetBatchEditResult(WidgetBatchEditOutcome.Applied, false));
		var handler = new BatchEditWidgetsRequestMessageHandler(service);

		var response = await handler.Handle(new BatchEditWidgetsRequest
			{
				EditedWidgetId = editedId ?? _edited.ToString(),
				WidgetIds = [_edited.ToString(), selectedId ?? _other.ToString()],
				BaselineData = "{}",
				EditedData = "{}"
			},
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.False);
			Assert.That(response.Error!.Code, Is.EqualTo("VALIDATION_ERROR"));
			Assert.That(service.Calls, Is.Zero);
		});
	}

	private static async Task<BatchEditWidgetsResponse> Handle(RecordingService service)
	{
		var handler = new BatchEditWidgetsRequestMessageHandler(service);
		return await handler.Handle(new BatchEditWidgetsRequest
			{
				EditedWidgetId = _edited.ToString(),
				WidgetIds = [_edited.ToString(), _other.ToString()],
				BaselineData = """{"label":"Before"}""",
				EditedData = """{"label":"After"}"""
			},
			CancellationToken.None);
	}

	private sealed class RecordingService : IWidgetBatchEditService
	{
		private readonly WidgetBatchEditResult _result;

		public RecordingService(WidgetBatchEditResult result)
		{
			_result = result;
		}

		public int Calls { get; private set; }

		public Guid EditedWidgetId { get; private set; }

		public IReadOnlyCollection<Guid> WidgetIds { get; private set; } = [];

		public string? BaselineData { get; private set; }

		public string? EditedData { get; private set; }

		public Task<WidgetBatchEditResult> ApplyAsync(
			Guid editedWidgetId,
			IReadOnlyCollection<Guid> widgetIds,
			string? baselineData,
			string? editedData,
			CancellationToken cancellationToken = default)
		{
			Calls++;
			EditedWidgetId = editedWidgetId;
			WidgetIds = widgetIds;
			BaselineData = baselineData;
			EditedData = editedData;
			return Task.FromResult(_result);
		}
	}
}
