using System.Text.Json;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;

namespace MacroDeck.Ui.Tests.UnitTests.Components;

[TestFixture]
public class UiTransitionTests
{
	private static UiTree Build(params UiElement[] children)
	{
		return UiViewBuilder.Build(new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
			new UiStack { Key = "root", Children = children });
	}

	private static UiTransition Slide()
	{
		return UiTransition.Of(TimeSpan.FromMilliseconds(600), UiComponentEasings.EaseOut);
	}

	[Test]
	public void A_transform_a_wrapper_and_a_text_run_carry_the_transition_as_duration_and_easing()
	{
		var tree = Build(new UiTransform
			{
				Key = "line",
				OffsetY = -1,
				Transition = Slide(),
				Children = [new UiTextRun { Key = "words", Text = "la la", Color = "#ffffff", Transition = Slide() }]
			},
			new UiModifier
			{
				Key = "fade",
				Opacity = 0.4,
				Transition = UiTransition.Of(TimeSpan.FromSeconds(1), UiComponentEasings.Linear),
				Child = new UiStack { Key = "logo" }
			});

		var line = tree.Root.Children[0];
		var fade = tree.Root.Children[1];

		Assert.Multiple(() =>
		{
			Assert.That(line.Properties["transition"].GetRawText(),
				Is.EqualTo("""{"duration":600,"easing":"easeOut"}"""));
			Assert.That(line.Children.Single().Properties["transition"].GetRawText(),
				Is.EqualTo("""{"duration":600,"easing":"easeOut"}"""));
			Assert.That(fade.Type, Is.EqualTo(UiComponents.Modifier));
			Assert.That(fade.Properties["transition"].GetRawText(),
				Is.EqualTo("""{"duration":1000,"easing":"linear"}"""));
		});
	}

	[Test]
	public void A_tree_without_a_transition_is_written_as_before()
	{
		var tree = Build(new UiTransform { Key = "line", OffsetY = -1 },
			new UiModifier { Key = "fade", Opacity = 0.4, Child = new UiStack { Key = "logo" } },
			new UiTextRun { Key = "words", Text = "la la" });

		Assert.That(tree.Root.Children.Select(node => node.Properties.ContainsKey("transition")),
			Is.All.False);
	}

	[Test]
	public void A_modifier_carrying_only_a_transition_wraps_its_child_in_its_own_node()
	{
		var tree = Build(new UiModifier
		{
			Key = "arriving",
			Transition = Slide(),
			Child = new UiTextRun { Key = "words", Text = "la la" }
		});

		var wrapper = tree.Root.Children.Single();

		Assert.Multiple(() =>
		{
			Assert.That(wrapper.Id, Is.EqualTo("root.arriving"));
			Assert.That(wrapper.Type, Is.EqualTo(UiComponents.Modifier));
			Assert.That(wrapper.Children.Single().Id, Is.EqualTo("root.arriving.words"));
		});
	}

	[Test]
	public void A_bound_transition_is_written_from_its_current_value()
	{
		var slow = false;
		var line = new UiTransform
		{
			Key = "line",
			Transition = UiValue.From(() => UiTransition.Of(TimeSpan.FromMilliseconds(slow ? 900 : 300)))
		};

		var before = Build(line).Root.Children.Single().Properties["transition"].GetRawText();
		slow = true;
		var after = Build(line).Root.Children.Single().Properties["transition"].GetRawText();

		Assert.Multiple(() =>
		{
			Assert.That(before, Is.EqualTo("""{"duration":300,"easing":"easeOut"}"""));
			Assert.That(after, Is.EqualTo("""{"duration":900,"easing":"easeOut"}"""));
		});
	}

	[TestCase(0.4, 0)]
	[TestCase(10_000.6, 0)]
	[TestCase(0.5, 1)]
	[TestCase(600.4, 600)]
	[TestCase(10_000, 10_000)]
	public void A_duration_is_rounded_to_whole_milliseconds_between_one_and_ten_seconds(
		double requested,
		int expected)
	{
		if (expected == 0)
		{
			Assert.Throws<ArgumentOutOfRangeException>(() =>
				UiTransition.Of(TimeSpan.FromMilliseconds(requested)));

			return;
		}

		Assert.That(UiTransition.Of(TimeSpan.FromMilliseconds(requested)).Duration,
			Is.EqualTo(TimeSpan.FromMilliseconds(expected)));
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase(" ")]
	public void An_easing_must_be_named(string? easing)
	{
		Assert.That(() => UiTransition.Of(TimeSpan.FromMilliseconds(600), easing!),
			Throws.InstanceOf<ArgumentException>());
	}

	[Test]
	public void A_transition_read_from_the_wire_clamps_its_duration_and_keeps_an_unknown_easing()
	{
		var read = JsonSerializer.Deserialize<UiTransition>("""{"duration":60000,"easing":"bounce"}""")!;

		Assert.Multiple(() =>
		{
			Assert.That(read.Duration, Is.EqualTo(UiTransition.MaxDuration));
			Assert.That(read.Easing, Is.EqualTo("bounce"));
			Assert.That(JsonSerializer.Serialize(read), Is.EqualTo("""{"duration":10000,"easing":"bounce"}"""));
		});
	}
}
