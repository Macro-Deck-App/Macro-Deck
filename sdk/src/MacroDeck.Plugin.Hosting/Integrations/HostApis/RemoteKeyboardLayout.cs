using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Sdk.Input;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

internal sealed class RemoteKeyboardLayout : IKeyboardLayoutApi
{
	private readonly HostStateCache _stateCache;
	private readonly Lock _gate = new();
	private volatile Dictionary<int, uint> _keysyms = [];

	public RemoteKeyboardLayout(HostStateCache stateCache)
	{
		_stateCache = stateCache;
		stateCache.KeyboardLayoutChanged += Refresh;
		Refresh();
	}

	public bool TryGetLinuxKeysym(int evdevCode, out uint keysym)
	{
		return _keysyms.TryGetValue(evdevCode, out keysym);
	}

	private void Refresh()
	{
		lock (_gate)
		{
			var keysyms = new Dictionary<int, uint>();
			var state = _stateCache.Get<KeyboardLayoutStateDto>(Protocol.Callbacks.HostApis.KeyboardLayout);
			foreach (var key in state?.LinuxKeys ?? [])
			{
				keysyms[key.EvdevCode] = key.Keysym;
			}

			_keysyms = keysyms;
		}
	}
}
