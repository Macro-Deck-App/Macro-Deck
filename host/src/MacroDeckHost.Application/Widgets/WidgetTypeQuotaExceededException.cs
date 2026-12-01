namespace MacroDeckHost.Application.Widgets;

public sealed class WidgetTypeQuotaExceededException(string ownerId, int limit)
	: InvalidOperationException($"'{ownerId}' already has {limit} widget types registered.");
