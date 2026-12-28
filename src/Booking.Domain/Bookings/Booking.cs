using Booking.Domain.ValueObjects;

namespace Booking.Domain.Bookings;

public sealed class Booking
{
    private Booking(Guid id, Guid roomId, TimeRange timeRange)
    {
        Id = id;
        RoomId = roomId;
        TimeRange = timeRange;
        Status = BookingStatus.Confirmed;
    }

    public Guid Id { get; }
    public Guid RoomId { get; }
    public TimeRange TimeRange { get; }
    public BookingStatus Status { get; private set; }

    public static Booking Create(Guid roomId, TimeRange timeRange, DateTimeOffset currentTime)
    {
        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room identifier must not be empty.", nameof(roomId));
        }

        ArgumentNullException.ThrowIfNull(timeRange);

        if (timeRange.Start < currentTime)
        {
            throw new ArgumentException("Booking start must not be in the past.", nameof(timeRange));
        }

        return Restore(Guid.NewGuid(), roomId, timeRange, BookingStatus.Confirmed);
    }

    public static Booking Restore(Guid id, Guid roomId, TimeRange timeRange, BookingStatus status)
    {
        if (id == Guid.Empty || roomId == Guid.Empty)
        {
            throw new ArgumentException("Booking and room identifiers must not be empty.");
        }

        ArgumentNullException.ThrowIfNull(timeRange);
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (timeRange.Duration < TimeSpan.FromMinutes(30) || timeRange.Duration > TimeSpan.FromHours(4))
        {
            throw new ArgumentException("Booking duration must be between 30 minutes and 4 hours, inclusive.", nameof(timeRange));
        }

        return new Booking(id, roomId, timeRange) { Status = status };
    }

    public void Cancel() => Status = BookingStatus.Cancelled;

    public bool BlocksAvailability(TimeRange requestedRange)
    {
        ArgumentNullException.ThrowIfNull(requestedRange);

        return Status == BookingStatus.Confirmed && TimeRange.Overlaps(requestedRange);
    }
}
