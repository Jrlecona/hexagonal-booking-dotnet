using Booking.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Booking.Infrastructure.Persistence.Configurations;

internal sealed class RoomConfiguration : IEntityTypeConfiguration<RoomRow>
{
    public void Configure(EntityTypeBuilder<RoomRow> builder)
    {
        builder.ToTable("Rooms", table =>
        {
            table.HasCheckConstraint("CK_Rooms_Id", "Id <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_Rooms_Name", "length(trim(Name, char(9) || char(10) || char(13) || ' ')) > 0");
            table.HasCheckConstraint("CK_Rooms_Capacity", "Capacity > 0 AND Capacity <= 2147483647");
            table.HasCheckConstraint("CK_Rooms_IsActive", "IsActive IN (0, 1)");
        });
        builder.HasKey(room => room.Id);
        builder.Property(room => room.Id).ValueGeneratedNever();
        builder.Property(room => room.Name).IsRequired();
        builder.Property(room => room.Capacity).IsRequired();
        builder.Property(room => room.IsActive).IsRequired();
    }
}
