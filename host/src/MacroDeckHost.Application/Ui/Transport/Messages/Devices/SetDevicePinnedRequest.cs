namespace MacroDeckHost.Application.Ui.Transport.Messages.Devices;

public class SetDevicePinnedRequest
{
	public Guid Id { get; set; }
	public bool Pinned { get; set; }
}
