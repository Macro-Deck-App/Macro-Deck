using System.Globalization;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Templates;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.Templates;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Variables;

[TestFixture]
public class TemplateVariablePreviewTests
{
	private TemplateVariableSynchronizer _templates = null!;
	private RenderTemplateRequestMessageHandler _handler = null!;

	[SetUp]
	public void SetUp()
	{
		var registry = new VariableRegistry();
		registry.Upsert(new VariableEntity
		{
			Id = Guid.CreateVersion7(),
			Name = "sides",
			Scope = VariableScope.Global,
			Type = VariableType.Numeric,
			Classification = VariableClassification.User,
			Value = "6"
		});
		_templates = new TemplateVariableSynchronizer(registry, new RecordingMediator());
		_handler = new RenderTemplateRequestMessageHandler(new VariableTemplateRenderer(registry), _templates);
	}

	[TearDown]
	public void TearDown()
	{
		_templates.Dispose();
	}

	[TestCase("Hello", false, false)]
	[TestCase("{{ 'hello' | upcase }}", false, false)]
	[TestCase("{{ math.random 1 101 }}", false, true)]
	[TestCase("{{ 1 | math.random 101 }}", false, true)]
	[TestCase("{{ math.uuid }}", false, true)]
	[TestCase("{{ vars.sides }}", true, false)]
	[TestCase("{{ vars.not_created_yet }}", true, false)]
	[TestCase("{{ date.now }}", true, false)]
	[TestCase("{{ 'now' | date: '%H:%M' }}", true, false)]
	[TestCase("{{ math.random 1 vars.sides }}", true, true)]
	public async Task A_preview_tells_whether_the_value_updates_by_itself_and_whether_it_is_random(
		string template,
		bool followsChanges,
		bool isRandom)
	{
		var response = await Render(template, "text");

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(response.TemplateError, Is.Null);
			Assert.That(response.FollowsChanges, Is.EqualTo(followsChanges));
			Assert.That(response.IsRandom, Is.EqualTo(isRandom));
		});
	}

	[Test]
	public async Task A_random_range_can_come_from_a_variable()
	{
		for (var i = 0; i < 50; i++)
		{
			var response = await Render("{{ math.random 1 vars.sides }}", "numeric");

			Assert.That(int.Parse(response.Value!, CultureInfo.InvariantCulture), Is.InRange(1, 5));
		}
	}

	[TestCase("{{ vars.sides | }}{% if %}")]
	[TestCase("{{ math.random 9 1 }}")]
	public async Task A_template_that_cannot_be_rendered_makes_no_claim_about_its_updates(string template)
	{
		var response = await Render(template, "numeric");

		Assert.Multiple(() =>
		{
			Assert.That(response.FollowsChanges, Is.Null);
			Assert.That(response.IsRandom, Is.Null);
		});
	}

	[Test]
	public async Task A_preview_for_something_other_than_a_variable_makes_no_claim_about_updates()
	{
		var response = await Render("{{ math.random 1 101 }}", null);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(response.FollowsChanges, Is.Null);
			Assert.That(response.IsRandom, Is.Null);
		});
	}

	private async Task<RenderTemplateResponse> Render(string template, string? resultType)
	{
		return await _handler.Handle(new RenderTemplateRequest { Template = template, ResultType = resultType },
			CancellationToken.None);
	}
}
