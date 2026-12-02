using System.Text.Json;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Sdk.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetApiTests
{
	/// <summary>
	/// A default interface member does not dispatch off the concrete type, so the default has to be
	/// observed through an <see cref="IWidgetApi" />-typed reference - exactly how the host reads a
	/// widget api it did not author. <see cref="Minimal" /> declares only the three members that predate
	/// <see cref="IWidgetApi.InvalidateIconAsync" />, proving an implementation compiled against an
	/// earlier SDK keeps compiling and keeps behaving exactly as before: the call resolves to the
	/// default and completes without throwing.
	/// </summary>
	[Test]
	public void InvalidateIconAsync_defaults_to_a_completed_no_op_for_an_implementer_that_predates_it()
	{
		IWidgetApi widgets = new Minimal();

		var task = widgets.InvalidateIconAsync("current-track");

		Assert.That(task.IsCompletedSuccessfully, Is.True);
	}

	[Test]
	public void WidgetsChanged_can_be_subscribed_and_removed_on_an_implementer_that_predates_it()
	{
		IWidgetApi widgets = new Minimal();
		EventHandler handler = (_, _) =>
		{
		};

		Assert.Multiple(() =>
		{
			Assert.That(() => widgets.WidgetsChanged += handler, Throws.Nothing);
			Assert.That(() => widgets.WidgetsChanged -= handler, Throws.Nothing);
		});
	}

	[Test]
	public async Task GetOwnedWidgetsAsync_answers_not_known_for_an_implementer_that_predates_it()
	{
		IWidgetApi widgets = new Minimal();

		var owned = await widgets.GetOwnedWidgetsAsync();

		Assert.That(owned, Is.Null);
	}

	[Test]
	public void A_snapshot_built_the_way_an_earlier_sdk_built_it_has_no_placement()
	{
		using var data = JsonDocument.Parse("{}");

		var snapshot = new WidgetDataSnapshot("w1", "com.example::board", data.RootElement.Clone());

		Assert.That(snapshot.Placement, Is.Null);
	}

	private sealed class Minimal : IWidgetApi
	{
		public IReadOnlyList<WidgetTargetInfo> GetWidgets()
		{
			return [];
		}

		public bool Exists(string widgetId)
		{
			return false;
		}

		public Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
		{
			return Task.FromResult(false);
		}
	}
}
