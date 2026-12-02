namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// The host surface a widget type provider registers against. Handed to
/// <see cref="IWidgetTypeProvider.InitializeAsync" /> and safe to retain for as long as the integration
/// runs.
/// </summary>
public interface IWidgetTypeProviderContext
{
	/// <summary>
	/// Registers a widget type, or replaces one already registered under the same provider-local id.
	/// Replacing is how a type's name, description, default data, schema or configuration flag changes:
	/// widgets already placed on a deck pick the new descriptor up without being touched.
	/// </summary>
	/// <remarks>
	/// <para>While the user has turned the integration off, the widget type is validated and its identity
	/// returned, but Macro Deck does not keep it; the provider is initialized again when the integration is
	/// turned back on.</para>
	/// <para>A provider may have at most 1024 widget types registered at a time. Registering a new id beyond
	/// that is refused and registers nothing: in process with <see cref="InvalidOperationException" />, from a
	/// plugin process as a host error with the code <c>WIDGET_TYPE_QUOTA_EXCEEDED</c>. Replacing a type that is
	/// already registered is never refused this way, and withdrawing one frees its place.</para>
	/// </remarks>
	/// <returns>The host-assigned identity, whose
	/// <see cref="WidgetTypeRegistration.WidgetTypeId" /> is what a widget stores as its type.</returns>
	/// <exception cref="ArgumentException">
	/// The descriptor's id or name is empty, the id is not a valid local id, the default data is not a JSON
	/// object, the data schema is not a valid JSON Schema, or the type declares configuration without one.
	/// </exception>
	Task<WidgetTypeRegistration> RegisterWidgetTypeAsync(
		WidgetTypeDescriptor widgetType,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// Withdraws a widget type. Widgets of that type keep their stored type and data and draw nothing until
	/// it is registered again, so withdrawing never destroys a deck. Unknown ids are ignored, so a provider
	/// racing a shutdown does not have to guard the call.
	/// </summary>
	/// <param name="widgetTypeId">The provider-local id the type was registered under.</param>
	Task UnregisterWidgetTypeAsync(string widgetTypeId, CancellationToken cancellationToken = default);
}
