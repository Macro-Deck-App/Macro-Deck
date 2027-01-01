using System.Text.Json;

namespace MacroDeckHost.Application.Mcp;

internal static class McpChangeData
{
	public const string RefPrefix = "@";

	public static string? Str(JsonElement? data, string name)
	{
		return data is { ValueKind: JsonValueKind.Object } value
			&& value.TryGetProperty(name, out var property)
			&& property.ValueKind == JsonValueKind.String
				? property.GetString()
				: null;
	}

	public static int? Int(JsonElement? data, string name)
	{
		return data is { ValueKind: JsonValueKind.Object } value
			&& value.TryGetProperty(name, out var property)
			&& property.ValueKind == JsonValueKind.Number
			&& property.TryGetInt32(out var number)
				? number
				: null;
	}

	public static bool? Bool(JsonElement? data, string name)
	{
		return data is { ValueKind: JsonValueKind.Object } value
			&& value.TryGetProperty(name, out var property)
			&& property.ValueKind is JsonValueKind.True or JsonValueKind.False
				? property.GetBoolean()
				: null;
	}

	public static string? RawJson(JsonElement? data, string name)
	{
		return data is { ValueKind: JsonValueKind.Object } value
			&& value.TryGetProperty(name, out var property)
			&& property.ValueKind is JsonValueKind.Object or JsonValueKind.Array
				? property.GetRawText()
				: null;
	}

	public static bool Has(JsonElement? data, string name)
	{
		return data is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(name, out _);
	}

	public static bool IsTextOrNull(JsonElement? data, string name)
	{
		return data?.GetProperty(name).ValueKind is JsonValueKind.String or JsonValueKind.Null;
	}

	public static string NormalizeOp(string op)
	{
		return op.Trim().ToLowerInvariant();
	}

	public static void RequireName(JsonElement? data, McpValidationContext context)
	{
		if (string.IsNullOrWhiteSpace(Str(data, "name")))
		{
			context.Problem("data.name", McpProblemCodes.InvalidData, "name is required.");
		}
	}

	public static void ReportUnknownFields(
		JsonElement? data,
		IReadOnlyList<string> known,
		McpValidationContext context)
	{
		if (data is not { ValueKind: JsonValueKind.Object } value)
		{
			return;
		}

		foreach (var property in value.EnumerateObject().Where(property => !known.Contains(property.Name)))
		{
			context.Problem($"data.{property.Name}",
				McpProblemCodes.InvalidData,
				$"This field does not exist here. Known fields: {string.Join(", ", known)}.");
		}
	}

	public static bool IsRef(string? id)
	{
		return id is not null && id.StartsWith(RefPrefix, StringComparison.Ordinal);
	}

	// An object of the same batch can be named in data, never as the object to change.
	public static bool RefusedAsRef(string? id, McpValidationContext context)
	{
		if (!IsRef(id))
		{
			return false;
		}

		if (!context.Declared.ContainsKey(id![RefPrefix.Length..]))
		{
			context.Problem("id", McpProblemCodes.RefUnresolved, $"'{id}' does not name an earlier create.");
		}
		else
		{
			context.Problem("id",
				McpProblemCodes.Unsupported,
				"Changing an object created in the same batch is not supported.");
		}

		return true;
	}

	public static bool TryId(string? id, McpValidationContext context, out Guid value)
	{
		value = Guid.Empty;
		if (RefusedAsRef(id, context))
		{
			return false;
		}

		if (!Guid.TryParse(id, out value))
		{
			context.Problem("id",
				McpProblemCodes.InvalidArgument,
				"id is required and must be an id from list or get.");
			return false;
		}

		return true;
	}

	public static bool Exists(string? id, string entity, McpValidationContext context, Func<Guid, bool> lookup)
	{
		if (IsRef(id))
		{
			if (context.Declared.TryGetValue(id![RefPrefix.Length..], out var declared) && declared == entity)
			{
				return true;
			}

			context.Problem("data",
				McpProblemCodes.RefUnresolved,
				$"'{id}' does not name an earlier {entity} create.");
			return true;
		}

		return Guid.TryParse(id, out var value) && lookup(value);
	}
}
