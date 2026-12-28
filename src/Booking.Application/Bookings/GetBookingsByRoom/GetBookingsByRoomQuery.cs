namespace Booking.Application.Bookings.GetBookingsByRoom;

public sealed record GetBookingsByRoomQuery(Guid RoomId, DateTimeOffset? Start = null, DateTimeOffset? End = null);
