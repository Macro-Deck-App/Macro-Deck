using MacroDeckHost.Domain.Entities;

namespace MacroDeckHost.Application.Persistence.Repositories;

public interface IDeviceIconRepository
{
	Task<DeviceIconEntity?> GetById(Guid deviceId);

	Task Save(Guid deviceId, string contentType, byte[] data);

	Task Remove(Guid deviceId);
}
