using MacroDeck.Sdk.Actions;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal sealed class FileSystemActionException : Exception
{
	public FileSystemActionException(ActionResult result)
	{
		Result = result;
	}

	public ActionResult Result { get; }
}
