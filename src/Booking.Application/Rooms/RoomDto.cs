namespace Booking.Application.Rooms;

public sealed record RoomDto(Guid Id, string Name, int Capacity, bool IsActive);
