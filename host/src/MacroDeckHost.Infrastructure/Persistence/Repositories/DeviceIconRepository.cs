using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace MacroDeckHost.Infrastructure.Persistence.Repositories;

public class DeviceIconRepository : IDeviceIconRepository
{
	private readonly DatabaseContext _context;

	public DeviceIconRepository(DatabaseContext context)
	{
		_context = context;
	}

	public Task<DeviceIconEntity?> GetById(Guid deviceId)
	{
		return _context.DeviceIcons.AsNoTracking().FirstOrDefaultAsync(i => i.Id == deviceId);
	}

	public async Task Save(Guid deviceId, string contentType, byte[] data)
	{
		var existing = await _context.DeviceIcons.FirstOrDefaultAsync(i => i.Id == deviceId);
		if (existing is null)
		{
			await _context.DeviceIcons.AddAsync(new DeviceIconEntity
			{
				Id = deviceId, ContentType = contentType, Data = data, CreatedAt = DateTime.UtcNow
			});
		}
		else
		{
			existing.ContentType = contentType;
			existing.Data = data;
		}

		await _context.SaveChangesAsync();
	}

	public Task Remove(Guid deviceId)
	{
		return _context.DeviceIcons.Where(i => i.Id == deviceId).ExecuteDeleteAsync();
	}
}
