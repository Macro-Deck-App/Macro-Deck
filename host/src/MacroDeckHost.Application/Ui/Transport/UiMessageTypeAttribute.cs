namespace MacroDeckHost.Application.Ui.Transport;

// Names a message on the wire when its type name must differ from what released clients listen to.
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class UiMessageTypeAttribute : Attribute
{
	public UiMessageTypeAttribute(string name)
	{
		Name = name;
	}

	public string Name { get; }
}
