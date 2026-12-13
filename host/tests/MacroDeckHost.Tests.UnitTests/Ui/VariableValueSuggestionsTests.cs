using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Actions;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Ui;

[TestFixture]
public class VariableValueSuggestionsTests
{
	private const string ProviderId = "scenes";

	private FakeIntegrationRegistry _integrations = null!;
	private VariableRegistry _variables = null!;
	private SceneProvider _provider = null!;
	private GetActionParameterOptionsRequestMessageHandler _handler = null!;

	[SetUp]
	public void SetUp()
	{
		_integrations = new FakeIntegrationRegistry();
		_provider = new SceneProvider { Id = ProviderId, IsInitialized = true };
		_integrations.Add(_provider);
		_variables = new VariableRegistry();
		_handler = new GetActionParameterOptionsRequestMessageHandler(_integrations,
			new EventRegistry(_integrations, [], Log.Logger),
			[new AppsSource()],
			_variables,
			new VariableCatalogProviders(_integrations),
			Log.Logger);
	}

	[Test]
	public async Task A_variable_with_fixed_values_offers_them()
	{
		var variable = Register(entity => entity.ValueOptions =
		[
			new ActionParameterOption { Value = "minimized", Label = LocalizedText.FromLiteral("Minimized") }
		]);

		var response = await Suggest(variable, null);

		Assert.That(response.Options.Select(option => option.Value), Is.EqualTo(new[] { "minimized" }));
	}

	[Test]
	public async Task A_variable_naming_a_host_source_is_answered_by_that_source_with_the_typed_filter()
	{
		var variable = Register(entity => entity.ValueOptionsSourceId = AppsSource.SourceId);

		var response = await Suggest(variable, "ob");

		Assert.Multiple(() =>
		{
			Assert.That(response.Options.Select(option => option.Value), Is.EqualTo(new[] { "app:ob" }));
			Assert.That(response.AllowsCustomValue, Is.True);
		});
	}

	[Test]
	public async Task A_variable_with_dynamic_suggestions_is_answered_by_its_owning_provider()
	{
		var variable = Register(entity => entity.HasDynamicValueOptions = true);

		var response = await Suggest(variable, "Game");

		Assert.Multiple(() =>
		{
			Assert.That(response.Options.Select(option => option.Value), Is.EqualTo(new[] { "Game scene" }));
			Assert.That(_provider.Asked, Is.EqualTo(new[] { ("current-scene", "Game") }));
		});
	}

	[Test]
	public async Task A_provider_is_never_asked_for_a_variable_that_did_not_declare_dynamic_suggestions()
	{
		var variable = Register(_ =>
		{
		});

		var response = await Suggest(variable, null);

		Assert.Multiple(() =>
		{
			Assert.That(response.Options, Is.Empty);
			Assert.That(response.AllowsCustomValue, Is.True);
			Assert.That(_provider.Asked, Is.Empty);
		});
	}

	[Test]
	public async Task An_unknown_variable_or_source_offers_nothing_and_still_allows_typing()
	{
		var unknownSource = Register(entity => entity.ValueOptionsSourceId = "nobody.knows");

		var forUnknownVariable = await Suggest(Guid.NewGuid().ToString(), null);
		var forUnknownSource = await Suggest(unknownSource, null);

		Assert.Multiple(() =>
		{
			Assert.That(forUnknownVariable.Options, Is.Empty);
			Assert.That(forUnknownVariable.AllowsCustomValue, Is.True);
			Assert.That(forUnknownSource.Options, Is.Empty);
			Assert.That(forUnknownSource.AllowsCustomValue, Is.True);
		});
	}

	private string Register(Action<VariableEntity> declare)
	{
		var entity = new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = "scenes_current_scene",
			Scope = VariableScope.Global,
			Type = Domain.Enums.VariableType.Text,
			Classification = VariableClassification.Integration,
			OwnerIntegrationId = ProviderId,
			DefinitionId = "current-scene"
		};
		declare(entity);
		_variables.Upsert(entity);
		return entity.Id.ToString();
	}

	private async Task<GetActionParameterOptionsResponse> Suggest(string variableId, string? filter)
	{
		return await _handler.Handle(new GetActionParameterOptionsRequest
			{
				ParameterName = "value", VariableId = variableId, Filter = filter
			},
			CancellationToken.None);
	}

	private sealed class AppsSource : IHostOptionsSource
	{
		public const string SourceId = "test.apps";

		public string Id => SourceId;

		public Task<DynamicOptionsResult> GetOptionsAsync(string? filter, CancellationToken cancellationToken)
		{
			return Task.FromResult(new DynamicOptionsResult
			{
				Options = [new ActionParameterOption { Value = $"app:{filter}" }], AllowsCustomValue = true
			});
		}
	}

	private sealed class SceneProvider : TestSupport.FakeVariableProviderIntegration, IVariableProvider
	{
		public List<(string LocalId, string? Filter)> Asked { get; } = [];

		public ValueTask<DynamicOptionsResult> GetValueOptionsAsync(
			VariableValueOptionsContext context,
			CancellationToken cancellationToken = default)
		{
			Asked.Add((context.LocalId, context.Filter));
			return ValueTask.FromResult(new DynamicOptionsResult
			{
				Options = [new ActionParameterOption { Value = "Game scene" }], AllowsCustomValue = true
			});
		}
	}
}
