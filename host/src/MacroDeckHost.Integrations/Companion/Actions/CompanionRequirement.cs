using MacroDeck.Sdk.Companion;

namespace MacroDeckHost.Integrations.Companion.Actions;

internal readonly record struct CompanionRequirement(
	string? Capability,
	bool AppOnly = false,
	string? Alternative = null)
{
	public static CompanionRequirement App { get; } = new(null, true);

	public static CompanionRequirement Of(string capability)
	{
		return new CompanionRequirement(capability);
	}

	public bool IsMetBy(CompanionDeviceState state)
	{
		if (AppOnly && state.ClientType == CompanionClientTypes.Browser)
		{
			return false;
		}

		return Capability is null
			|| Offers(state, Capability)
			|| Alternative is not null && Offers(state, Alternative);
	}

	private static bool Offers(CompanionDeviceState state, string capability)
	{
		return state.Capabilities.Contains(capability) || state.RequestableCapabilities.Contains(capability);
	}
}
