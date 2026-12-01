using System.Text;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Application.Widgets;

public interface IWidgetDataWriter
{
	Task<WidgetDataWriteResult> WriteAsync(
		string ownerId,
		string widgetId,
		JsonElement data,
		CancellationToken cancellationToken = default);
}

// The owner is the authenticated caller, never anything a request names, so a provider only ever writes
// widgets of the types it registered under its own id.
public sealed class WidgetDataWriter : IWidgetDataWriter
{
	private const int MaxProblemsShown = 3;

	private readonly IFolderCache _folders;
	private readonly IWidgetDataSchemaProvider _schemas;
	private readonly IWidgetDataWriteLock _writeLock;
	private readonly IServiceScopeFactory _scopeFactory;

	public WidgetDataWriter(
		IFolderCache folders,
		IWidgetDataSchemaProvider schemas,
		IWidgetDataWriteLock writeLock,
		IServiceScopeFactory scopeFactory)
	{
		_folders = folders;
		_schemas = schemas;
		_writeLock = writeLock;
		_scopeFactory = scopeFactory;
	}

	public async Task<WidgetDataWriteResult> WriteAsync(
		string ownerId,
		string widgetId,
		JsonElement data,
		CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrEmpty(ownerId) || !Guid.TryParse(widgetId, out var id))
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.NotFound, "No widget matches this id.");
		}

		using var _ = await _writeLock.AcquireAsync(id, cancellationToken);

		var widget = _folders.GetAllFolders().SelectMany(folder => folder.Widgets).FirstOrDefault(w => w.Id == id);
		if (widget is null)
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.NotFound, "No widget matches this id.");
		}

		if (!QualifiedId.TryParse(widget.Type, out var type)
			|| !string.Equals(type.OwnerId, ownerId, StringComparison.Ordinal))
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.NotOwned,
				"The widget's type is not provided by this plugin.");
		}

		if (Refusal(widget, data, out var json) is { } refusal)
		{
			return refusal;
		}

		await using var scope = _scopeFactory.CreateAsyncScope();
		var result = await scope.ServiceProvider.GetRequiredService<IWidgetService>()
			.UpdateData(id, json, WidgetUpdateSource.TypeProvider);

		return result.Success
			? WidgetDataWriteResult.Succeeded()
			: WidgetDataWriteResult.Failed(WidgetDataWriteError.NotFound, "No widget matches this id.");
	}

	private WidgetDataWriteResult? Refusal(WidgetEntity widget, JsonElement data, out string json)
	{
		json = string.Empty;

		if (data.ValueKind != JsonValueKind.Object)
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.InvalidData, "Widget data must be a JSON object.");
		}

		json = data.GetRawText();
		if (Encoding.UTF8.GetByteCount(json) > ProtocolLimits.MaxWidgetDataBytes)
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.TooLarge,
				$"Widget data may be at most {ProtocolLimits.MaxWidgetDataBytes} bytes.");
		}

		if (_schemas.TryGet(widget.Type, out var schema))
		{
			var problems = WidgetDataSchema.Validate(schema, data);
			if (problems.Count > 0)
			{
				var shown = string.Join("; ",
					problems.Take(MaxProblemsShown)
						.Select(p => $"{(string.IsNullOrEmpty(p.Pointer) ? "(root)" : p.Pointer)}: {p.Message}"));
				return WidgetDataWriteResult.Failed(WidgetDataWriteError.InvalidData, Bounded(shown));
			}
		}

		// A secret reference makes the host delete or clone that secret with the widget, so a provider may
		// keep the references its widget already holds but never add one.
		var held = SecretReferences.Extract(widget.Data).ToHashSet();
		if (SecretReferences.Extract(json).Any(secretId => !held.Contains(secretId)))
		{
			return WidgetDataWriteResult.Failed(WidgetDataWriteError.InvalidData,
				"Widget data may not reference a secret the widget does not already reference.");
		}

		return null;
	}

	private static string Bounded(string message)
	{
		return message.Length <= ProtocolLimits.MaxErrorMessageLength
			? message
			: message[..ProtocolLimits.MaxErrorMessageLength];
	}
}
