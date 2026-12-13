namespace MacroDeck.Sdk.Variables;

/// <summary>
/// What <see cref="IVariableProvider.GetValueOptionsAsync"/> is asked for.
/// </summary>
public sealed class VariableValueOptionsContext
{
	/// <summary>The provider-local id of the variable to suggest values for.</summary>
	public required string LocalId { get; init; }

	/// <summary>What the user has typed so far, or <c>null</c>. A provider may filter by it or ignore
	/// it; the editor does not filter the answer again.</summary>
	public string? Filter { get; init; }
}
