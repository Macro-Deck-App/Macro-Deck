using MacroDeckHost.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MacroDeckHost.Infrastructure.Persistence.EntityConfigurations;

public class DeviceIconEntityConfig : BaseEntityConfig<DeviceIconEntity>
{
	public DeviceIconEntityConfig()
		: base("device_icon", "di_")
	{
	}

	public override void Configure(EntityTypeBuilder<DeviceIconEntity> builder)
	{
		base.Configure(builder);

		builder.Property(x => x.ContentType).HasColumnName(ColumnPrefix + "content_type");
		builder.Property(x => x.Data).HasColumnName(ColumnPrefix + "data");
		builder.HasOne<DeviceEntity>()
			.WithOne()
			.HasForeignKey<DeviceIconEntity>(x => x.Id)
			.OnDelete(DeleteBehavior.Cascade);
	}
}
