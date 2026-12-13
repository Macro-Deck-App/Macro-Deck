using Serilog;

namespace MacroDeckHost.Platform.Keyboard;

public static class KeyboardLayoutWatcherFactory
{
	private static readonly ILogger _logger = Log.ForContext(typeof(KeyboardLayoutWatcherFactory));

	public static IKeyboardLayoutWatcher Create()
	{
		if (OperatingSystem.IsLinux() && LinuxKeyboardLayoutWatcher.IsAvailable)
		{
			_logger.Information("Keyboard layout watcher selected: {Description}", "X11 XKB (Linux)");
			return new LinuxKeyboardLayoutWatcher();
		}

		_logger.Information("Keyboard layout watcher selected: {Description}", "unsupported");
		return new NullKeyboardLayoutWatcher();
	}
}
