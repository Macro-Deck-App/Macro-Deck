namespace MacroDeck.Sdk.Input;

/// <summary>The <see cref="IKeyboardLayoutApi" /> of a context that cannot ask Macro Deck: it knows no layout.</summary>
public sealed class UnavailableKeyboardLayout : IKeyboardLayoutApi
{
	public static readonly UnavailableKeyboardLayout Instance = new();

	private UnavailableKeyboardLayout()
	{
	}

	public bool TryGetLinuxKeysym(int evdevCode, out uint keysym)
	{
		keysym = 0;
		return false;
	}
}
