using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Domain.Entities;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class InMemoryDeviceIconRepository : IDeviceIconRepository
{
	public Dictionary<Guid, DeviceIconEntity> Icons { get; } = [];

	public Task<DeviceIconEntity?> GetById(Guid deviceId)
	{
		return Task.FromResult(Icons.GetValueOrDefault(deviceId));
	}

	public Task Save(Guid deviceId, string contentType, byte[] data)
	{
		Icons[deviceId] = new DeviceIconEntity { Id = deviceId, ContentType = contentType, Data = data };
		return Task.CompletedTask;
	}

	public Task Remove(Guid deviceId)
	{
		Icons.Remove(deviceId);
		return Task.CompletedTask;
	}
}
