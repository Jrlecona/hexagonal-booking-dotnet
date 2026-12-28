namespace Booking.Application.Rooms.CheckRoomAvailability;

public sealed record CheckRoomAvailabilityQuery(Guid RoomId, DateTimeOffset Start, DateTimeOffset End);
