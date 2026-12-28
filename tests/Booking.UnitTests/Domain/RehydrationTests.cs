using Booking.Domain.Bookings;
using Booking.Domain.Rooms;
using Booking.Domain.ValueObjects;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.UnitTests.Domain;

public sealed class RehydrationTests
{
    private static readonly DateTimeOffset HistoricalStart = new(2000, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Cancelled)]
    public void Restore_PreservesHistoricalBookingIdentityStateAndInterval(BookingStatus status)
    {
        Guid id = Guid.NewGuid();
        Guid roomId = Guid.NewGuid();
        var range = TimeRange.Create(HistoricalStart, HistoricalStart.AddHours(1));

        var booking = BookingAggregate.Restore(id, roomId, range, status);

        Assert.Equal(id, booking.Id);
        Assert.Equal(roomId, booking.RoomId);
        Assert.Equal(status, booking.Status);
        Assert.Equal(range, booking.TimeRange);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("room-id")]
    [InlineData("status")]
    [InlineData("duration")]
    [InlineData("null-range")]
    public void Restore_DoesNotBypassTimelessBookingInvariants(string invalid)
    {
        var range = TimeRange.Create(HistoricalStart, HistoricalStart.AddHours(1));
        Guid id = invalid == "id" ? Guid.Empty : Guid.NewGuid();
        Guid roomId = invalid == "room-id" ? Guid.Empty : Guid.NewGuid();
        BookingStatus status = invalid == "status" ? (BookingStatus)9 : BookingStatus.Confirmed;
        if (invalid == "duration")
        {
            range = TimeRange.Create(HistoricalStart, HistoricalStart.AddTicks(1));
        }

        Assert.ThrowsAny<ArgumentException>(() => BookingAggregate.Restore(id, roomId, invalid == "null-range" ? null! : range, status));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Restore_PreservesRoomIdentityAndActivity(bool active)
    {
        Guid id = Guid.NewGuid();
        var room = Room.Restore(id, "Room", 8, active);
        Assert.Equal(id, room.Id);
        Assert.Equal(active, room.IsActive);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("capacity")]
    public void Restore_DoesNotBypassRoomInvariants(string invalid)
    {
        Assert.ThrowsAny<ArgumentException>(() => Room.Restore(
            invalid == "id" ? Guid.Empty : Guid.NewGuid(), invalid == "name" ? " " : "Room", invalid == "capacity" ? 0 : 8, true));
    }
}
