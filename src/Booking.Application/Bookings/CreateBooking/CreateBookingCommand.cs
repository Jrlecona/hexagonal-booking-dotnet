namespace Booking.Application.Bookings.CreateBooking;

public sealed record CreateBookingCommand(Guid RoomId, DateTimeOffset Start, DateTimeOffset End);
