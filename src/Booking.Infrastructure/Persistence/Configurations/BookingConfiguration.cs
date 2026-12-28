using Booking.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Booking.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<BookingRow>
{
    public void Configure(EntityTypeBuilder<BookingRow> builder)
    {
        builder.ToTable("Bookings", table =>
        {
            table.HasCheckConstraint("CK_Bookings_Id", "Id <> '00000000-0000-0000-0000-000000000000'");
            table.HasCheckConstraint("CK_Bookings_Timestamps", "StartUtcTicks >= 0 AND EndUtcTicks <= 3155378975999999999 AND EndUtcTicks > StartUtcTicks");
            table.HasCheckConstraint("CK_Bookings_Duration", "EndUtcTicks - StartUtcTicks BETWEEN 18000000000 AND 144000000000");
            table.HasCheckConstraint("CK_Bookings_Status", "Status IN (0, 1)");
        });
        builder.HasKey(booking => booking.Id);
        builder.Property(booking => booking.Id).ValueGeneratedNever();
        builder.Property(booking => booking.StartUtcTicks).HasColumnType("INTEGER");
        builder.Property(booking => booking.EndUtcTicks).HasColumnType("INTEGER");
        builder.HasOne<RoomRow>().WithMany().HasForeignKey(booking => booking.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(booking => new { booking.RoomId, booking.StartUtcTicks });
        builder.HasIndex(booking => new { booking.RoomId, booking.StartUtcTicks, booking.EndUtcTicks })
            .HasDatabaseName("IX_Bookings_Confirmed_Range").HasFilter("Status = 0");
    }
}
