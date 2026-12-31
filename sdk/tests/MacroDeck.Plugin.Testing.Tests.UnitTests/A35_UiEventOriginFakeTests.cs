using MacroDeck.Localization;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk.Ui;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A35UiEventOriginFakeTests
{
	[Test]
	public async Task It_records_what_a_session_showed_on_its_client()
	{
		var origin = new FakeUiEventOrigin("client-a");

		var reported = await origin.ReportFailureAsync(LocalizedText.FromLiteral("Offline."));
		var opened = await origin.ShowModalAsync(new ModalDefinition { ViewId = "details" });

		Assert.Multiple(() =>
		{
			Assert.That(reported, Is.True);
			Assert.That(opened, Is.True);
			Assert.That(origin.ReportedFailures.Single().Literal, Is.EqualTo("Offline."));
			Assert.That(origin.OpenedModals.Single().ViewId, Is.EqualTo("details"));
		});
	}

	[Test]
	public async Task A_client_that_went_away_is_answered_as_macro_deck_answers_it()
	{
		var origin = new FakeUiEventOrigin("client-a") { IsAttached = false };

		var reported = await origin.ReportFailureAsync(LocalizedText.FromLiteral("Offline."));
		var answer = await origin.ShowModalAsync<string>(new ModalDefinition { ViewId = "details" });

		Assert.Multiple(() =>
		{
			Assert.That(reported, Is.False);
			Assert.That(answer.Cancelled, Is.True);
			Assert.That(origin.ReportedFailures, Is.Empty);
		});
	}

	[Test]
	public async Task A_dialog_answers_with_the_scripted_value()
	{
		var origin = new FakeUiEventOrigin
			{ ModalAnswer = _ => System.Text.Json.JsonSerializer.SerializeToElement("yes") };

		var answer = await origin.ShowModalAsync<string>(new ModalDefinition { ViewId = "confirm" });

		Assert.That(answer.Value, Is.EqualTo("yes"));
	}

	[Test]
	public async Task It_records_the_links_a_session_opened_while_the_client_is_attached()
	{
		var origin = new FakeUiEventOrigin("client-a");

		var opened = await origin.OpenUrlAsync(new Uri("https://example.com/article"));
		origin.IsAttached = false;
		var afterLeaving = await origin.OpenUrlAsync(new Uri("https://example.com/other"));

		Assert.Multiple(() =>
		{
			Assert.That(opened, Is.True);
			Assert.That(afterLeaving, Is.False);
			Assert.That(origin.OpenedUrls, Is.EqualTo(new[] { new Uri("https://example.com/article") }));
		});
	}

	[Test]
	public async Task A_link_that_is_not_http_is_refused_as_macro_deck_refuses_it()
	{
		var origin = new FakeUiEventOrigin("client-a");

		await Assert.MultipleAsync(async () =>
		{
			await Assert.ThrowsAsync<ArgumentException>(() => origin.OpenUrlAsync(new Uri("javascript:alert(1)")));
			Assert.That(origin.OpenedUrls, Is.Empty);
		});
	}

	[Test]
	public async Task An_upload_added_to_the_fake_is_read_back_and_any_other_is_not_found()
	{
		var origin = new FakeUiEventOrigin("client-a");
		origin.AddUpload("u1", "MsgBox 1"u8.ToArray());

		var read = await origin.ReadUploadAsync("u1");
		origin.RemoveUpload("u1");

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(read.ToArray(), Is.EqualTo("MsgBox 1"u8.ToArray()));
			await Assert.ThrowsAsync<UiUploadNotFoundException>(() => origin.ReadUploadAsync("u1"));
			await Assert.ThrowsAsync<UiUploadNotFoundException>(() => origin.ReadUploadAsync("u2"));
		});
	}
}
