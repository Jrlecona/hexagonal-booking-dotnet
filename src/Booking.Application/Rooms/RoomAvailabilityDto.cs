namespace Booking.Application.Rooms;

public sealed record RoomAvailabilityDto(Guid RoomId, DateTimeOffset Start, DateTimeOffset End, bool IsAvailable);
