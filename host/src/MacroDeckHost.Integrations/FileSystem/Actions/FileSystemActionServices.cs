using MacroDeck.Sdk;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using Serilog;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed record FileSystemActionServices(
	ITrash Trash,
	OwnChanges OwnChanges,
	Func<IIntegrationContext?> Context,
	ILogger Logger,
	Action<string, string> MoveDirectory,
	FileSystemActivity Activity,
	Func<Task> ActionRecorded);
