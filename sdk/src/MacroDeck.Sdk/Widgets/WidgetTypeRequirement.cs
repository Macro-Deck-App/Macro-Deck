namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// Something a widget type needs another integration to provide before Macro Deck offers it in the widget
/// picker. See <see cref="WidgetTypeDescriptor.RequiresAnyOf" />.
/// </summary>
/// <param name="Capability">
/// The capability that has to be provided, one of the <see cref="WidgetTypeCapabilities" /> values. Must not
/// be blank, or the widget type is rejected. A capability this Macro Deck release does not know counts as
/// not provided.
/// </param>
/// <param name="Feature">
/// A feature the capability has to include, or none for the capability alone. Only
/// <see cref="WidgetTypeCapabilities.AiAgentProvider" /> defines features, in
/// <see cref="WidgetTypeCapabilities.AiAgentFeatures" />; a feature on any other capability, or one this
/// release does not know, counts as not provided. Must not be whitespace, or the widget type is rejected.
/// </param>
public sealed record WidgetTypeRequirement(string Capability, string? Feature = null);
