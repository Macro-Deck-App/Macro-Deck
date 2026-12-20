using MacroDeck.Plugin.Protocol.Capabilities.WidgetTypeProvider;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Plugin.Hosting.Capabilities.WidgetTypeProvider;

/// <summary>Maps between the SDK's widget type descriptor and its wire shape.</summary>
internal static class WidgetTypeDescriptorMapper
{
	public static WidgetTypeDescriptorDto ToDto(WidgetTypeDescriptor widgetType)
	{
		ArgumentNullException.ThrowIfNull(widgetType);

		return new WidgetTypeDescriptorDto
		{
			Id = widgetType.Id,
			Name = widgetType.Name,
			Description = widgetType.Description,
			DefaultData = widgetType.DefaultData,
			DataSchema = widgetType.DataSchema,
			HasConfiguration = widgetType.HasConfiguration,
			HasSetup = widgetType.HasSetup,
			SupportsFlows = widgetType.SupportsFlows,
			AppearanceProperties = widgetType.AppearanceProperties is { } properties
				? [.. properties.Select(property => (int)property)]
				: null,
			DefaultShortPressAction = widgetType.DefaultShortPressAction is { } action
				? new WidgetDefaultActionDto { ActionId = action.ActionId, Parameters = action.Parameters }
				: null,
			RequiresAnyOf = widgetType.RequiresAnyOf is { } requirements
				?
				[
					.. requirements.Select(requirement => new WidgetTypeRequirementDto
					{
						Capability = requirement.Capability, Feature = requirement.Feature
					})
				]
				: null,
			Metadata = widgetType.Metadata
		};
	}
}
