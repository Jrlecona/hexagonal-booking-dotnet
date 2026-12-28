using Booking.Domain.Bookings;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.Application.Bookings;

public sealed record BookingDto(Guid Id, Guid RoomId, DateTimeOffset Start, DateTimeOffset End, BookingStatus Status)
{
    internal static BookingDto FromDomain(BookingAggregate booking) =>
        new(booking.Id, booking.RoomId, booking.TimeRange.Start, booking.TimeRange.End, booking.Status);
}
