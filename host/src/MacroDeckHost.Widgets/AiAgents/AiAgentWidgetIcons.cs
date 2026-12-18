using System.Runtime.CompilerServices;
using MacroDeck.Ui.Model.Resources;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Ui.Resources;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentWidgetIcons
{
	private const string BotName = "bot";

	private static readonly ConditionalWeakTable<IUiResourceStore, Lazy<UiResource>> _registrations = new();

	internal static UiResource EnsureRegistered(IUiResourceStore store)
	{
		ArgumentNullException.ThrowIfNull(store);

		return _registrations.GetValue(store,
				static registryStore => new Lazy<UiResource>(() => Register(registryStore)))
			.Value;
	}

	private static UiResource Register(IUiResourceStore store)
	{
		var assembly = typeof(AiAgentWidgetIcons).Assembly;
		var resourceName = Array.Find(assembly.GetManifestResourceNames(),
				candidate => candidate.EndsWith($".AiAgents.Icons.{BotName}.svg", StringComparison.Ordinal))
			?? throw new InvalidOperationException($"The {BotName} icon is not embedded in "
				+ $"'{assembly.GetName().Name}'.");

		using var stream = assembly.GetManifestResourceStream(resourceName)!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);

		return store.Register(new UiResourceRegistration
		{
			OwnerId = AiAgentWidgetTypes.OwnerId,
			Name = BotName,
			MediaType = "image/svg+xml",
			Content = memory.ToArray()
		});
	}
}
