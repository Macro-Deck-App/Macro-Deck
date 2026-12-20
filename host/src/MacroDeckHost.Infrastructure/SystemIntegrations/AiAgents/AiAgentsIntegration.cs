using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Localization;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Infrastructure.SystemIntegrations.AiAgents;

[MacroDeckIntegration]
public sealed class AiAgentsIntegration : IIntegration, ISystemIntegration, IWidgetTypeProvider
{
	private const string OverviewSchema
		= """{"type":"object","properties":{"providers":{"type":"array","items":{"type":"string"}},"agents":{"type":"array","items":{"type":"string"},"description":"Agent names; empty shows all"},"showFinished":{"type":"boolean"},"allowAnswers":{"type":"boolean","description":"Allow answering requests, sending prompts and controlling sessions"},"flows":{"type":["string","array"]},"accentColor":{"type":["string","null"],"description":"#rrggbb"},"backgroundColor":{"type":["string","null"],"description":"#rrggbb or transparent"}}}""";

	private const string OverviewData = """{"providers":[],"showFinished":false,"allowAnswers":true}""";

	private const string SessionSchema
		= """{"type":"object","properties":{"sessionMode":{"type":"string","enum":["filter","chosen"]},"session":{"type":"string"},"providers":{"type":"array","items":{"type":"string"}},"agents":{"type":"array","items":{"type":"string"},"description":"Agent names; empty shows all"},"kinds":{"type":"array","items":{"type":"string"}},"statuses":{"type":"array","items":{"type":"string"}},"project":{"type":"string"},"allowAnswers":{"type":"boolean","description":"Allow answering requests, sending prompts and controlling sessions"},"accentColor":{"type":["string","null"],"description":"#rrggbb"},"backgroundColor":{"type":["string","null"],"description":"#rrggbb or transparent"}}}""";

	private const string SessionData
		= """{"sessionMode":"filter","session":"","providers":[],"kinds":[],"statuses":[],"project":"","allowAnswers":true}""";

	private const string UsageSchema
		= """{"type":"object","properties":{"accounts":{"type":"array","items":{"type":"string"}},"value":{"type":"string","enum":["used","remaining"]},"flows":{"type":["string","array"]},"accentColor":{"type":["string","null"],"description":"#rrggbb"},"backgroundColor":{"type":["string","null"],"description":"#rrggbb or transparent"}}}""";

	private const string UsageData = """{"accounts":[],"value":"used"}""";

	private const string UsageLimitSchema
		= """{"type":"object","properties":{"limit":{"type":"string"},"style":{"type":"string","enum":["ring","bar"]},"value":{"type":"string","enum":["used","remaining"]},"flows":{"type":["string","array"]},"accentColor":{"type":["string","null"],"description":"#rrggbb"},"backgroundColor":{"type":["string","null"],"description":"#rrggbb or transparent"}}}""";

	private const string UsageLimitData = """{"limit":"","style":"ring","value":"used"}""";

	private static readonly WidgetTypeRequirement _sessions
		= new(WidgetTypeCapabilities.AiAgentProvider, WidgetTypeCapabilities.AiAgentFeatures.Sessions);

	private static readonly WidgetTypeRequirement _interactions
		= new(WidgetTypeCapabilities.AiAgentProvider, WidgetTypeCapabilities.AiAgentFeatures.Interactions);

	private static readonly WidgetTypeRequirement _usage
		= new(WidgetTypeCapabilities.AiAgentProvider, WidgetTypeCapabilities.AiAgentFeatures.Usage);

	public string Id => AiAgentWidgetTypes.OwnerId;

	public LocalizedText Name => AppStrings.Integrations.AiAgents.Name();

	public string Version => "1.0.0";

	public IReadOnlyList<IActionDefinition> Actions => [];

	public bool IsActive => true;

	public bool IsInitialized => true;

	public Task InitializeAsync(IIntegrationContext context)
	{
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		return Task.CompletedTask;
	}

	public async Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		foreach (var widgetType in GetWidgetTypes())
		{
			await context.RegisterWidgetTypeAsync(widgetType, cancellationToken);
		}
	}

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes()
	{
		return
		[
			WidgetType(AiAgentWidgetTypes.OverviewLocalId,
				Strings.Overview.Name(),
				Strings.Overview.Description(),
				OverviewData,
				OverviewSchema,
				true,
				[_sessions, _interactions]),
			WidgetType(AiAgentWidgetTypes.SessionLocalId,
				Strings.Session.Name(),
				Strings.Session.Description(),
				SessionData,
				SessionSchema,
				false,
				[_sessions]),
			WidgetType(AiAgentWidgetTypes.UsageLocalId,
				Strings.Usage.Name(),
				Strings.Usage.Description(),
				UsageData,
				UsageSchema,
				true,
				[_usage]),
			WidgetType(AiAgentWidgetTypes.UsageLimitLocalId,
				Strings.UsageLimit.Name(),
				Strings.UsageLimit.Description(),
				UsageLimitData,
				UsageLimitSchema,
				true,
				[_usage])
		];
	}

	private static WidgetTypeDescriptor WidgetType(
		string localId,
		LocalizedText name,
		LocalizedText description,
		string defaultData,
		string dataSchema,
		bool supportsFlows,
		IReadOnlyList<WidgetTypeRequirement> requiresAnyOf)
	{
		return new WidgetTypeDescriptor(localId, name, description, defaultData, dataSchema, true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor],
			SupportsFlows = supportsFlows,
			RequiresAnyOf = requiresAnyOf
		};
	}
}
