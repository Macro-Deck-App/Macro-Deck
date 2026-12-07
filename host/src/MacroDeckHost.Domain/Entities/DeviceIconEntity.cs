namespace MacroDeckHost.Domain.Entities;

public class DeviceIconEntity : BaseEntity
{
	public required string ContentType { get; set; }

	public required byte[] Data { get; set; }
}
