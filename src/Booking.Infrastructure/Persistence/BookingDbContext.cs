using Booking.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure.Persistence;

public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : DbContext(options)
{
    public DbSet<RoomRow> Rooms => Set<RoomRow>();
    public DbSet<BookingRow> Bookings => Set<BookingRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);

    internal void RequireStandaloneWrite()
    {
        if (Database.CurrentTransaction is not null || ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("Repository writes own their transaction/save boundary and require no pending changes.");
        }
    }
}
