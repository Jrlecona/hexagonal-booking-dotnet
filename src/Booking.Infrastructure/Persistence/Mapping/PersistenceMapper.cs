using Booking.Domain.Bookings;
using Booking.Domain.Rooms;
using Booking.Domain.ValueObjects;
using Booking.Infrastructure.Persistence.Entities;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.Infrastructure.Persistence.Mapping;

public static class PersistenceMapper
{
    public static RoomRow ToRow(Room room) => new()
    {
        Id = room.Id,
        Name = room.Name,
        Capacity = room.Capacity,
        IsActive = room.IsActive
    };

    public static Room ToDomain(RoomRow room) => Room.Restore(room.Id, room.Name, room.Capacity, room.IsActive);

    public static BookingRow ToRow(BookingAggregate booking) => new()
    {
        Id = booking.Id,
        RoomId = booking.RoomId,
        StartUtcTicks = booking.TimeRange.Start.UtcTicks,
        EndUtcTicks = booking.TimeRange.End.UtcTicks,
        Status = (int)booking.Status
    };

    public static BookingAggregate ToDomain(BookingRow booking) => BookingAggregate.Restore(
        booking.Id, booking.RoomId,
        TimeRange.Create(new DateTimeOffset(booking.StartUtcTicks, TimeSpan.Zero), new DateTimeOffset(booking.EndUtcTicks, TimeSpan.Zero)),
        (BookingStatus)booking.Status);
}
