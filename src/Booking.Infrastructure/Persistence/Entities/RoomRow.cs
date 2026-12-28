namespace Booking.Infrastructure.Persistence.Entities;

public sealed class RoomRow
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public int Capacity { get; set; }
    public bool IsActive { get; set; }
}
