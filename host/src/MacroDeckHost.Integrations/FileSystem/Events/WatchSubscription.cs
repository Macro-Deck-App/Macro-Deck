using System.Text.Json;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.FileSystem.Native;

namespace MacroDeckHost.Integrations.FileSystem.Events;

internal sealed record WatchSubscription(string Folder, string Filter, bool Recursive)
{
	private const string EqualsOperator = "==";

	public NameFilter Names => NameFilter.Parse(Filter);

	public static IReadOnlyList<WatchSubscription> From(IReadOnlyList<EventBinding> bindings)
	{
		var subscriptions = new List<WatchSubscription>();
		foreach (var binding in bindings)
		{
			if (FromBinding(binding) is { } subscription && !subscriptions.Contains(subscription))
			{
				subscriptions.Add(subscription);
			}
		}

		return subscriptions;
	}

	public static WatchSubscription? FromBinding(EventBinding binding)
	{
		if (!FileSystemEventIds.All.Contains(binding.EventId)
			|| ReadText(binding, FileSystemEventPayload.Folder) is not { } folder
			|| ReadText(binding, FileSystemEventPayload.Filter) is not { } filter
			|| ReadFlag(binding, FileSystemEventPayload.Recursive) is not { } recursive)
		{
			return null;
		}

		return new WatchSubscription(folder, filter, recursive);
	}

	private static JsonElement? Effective(EventBinding binding, string name)
	{
		return binding.Parameters.TryGetValue(name, out var value) && value.Operator == EqualsOperator
			? value.ResolvedValue ?? value.Value
			: null;
	}

	private static string? ReadText(EventBinding binding, string name)
	{
		return Effective(binding, name) is { ValueKind: JsonValueKind.String } element
			&& element.GetString() is { Length: > 0 } text
				? text
				: null;
	}

	private static bool? ReadFlag(EventBinding binding, string name)
	{
		return Effective(binding, name) switch
		{
			{ ValueKind: JsonValueKind.True } => true,
			{ ValueKind: JsonValueKind.False } => false,
			{ ValueKind: JsonValueKind.String } element when bool.TryParse(element.GetString(), out var flag) => flag,
			_ => null
		};
	}
}
