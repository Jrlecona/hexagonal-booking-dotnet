namespace Booking.Infrastructure.Persistence.Entities;

public sealed class BookingRow
{
    public Guid Id { get; set; }
    public Guid RoomId { get; set; }
    public long StartUtcTicks { get; set; }
    public long EndUtcTicks { get; set; }
    public int Status { get; set; }
}
