using Booking.Domain.Bookings;
using Booking.Domain.ValueObjects;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.UnitTests.Domain;

public sealed class BookingTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid RoomId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Create_ProducesConfirmedBookingWithUniqueIdentityAndRoomReference()
    {
        var range = TimeRange.Create(Now.AddHours(1), Now.AddHours(2));

        var booking = BookingAggregate.Create(RoomId, range, Now);
        var other = BookingAggregate.Create(RoomId, range, Now);

        Assert.NotEqual(Guid.Empty, booking.Id);
        Assert.NotEqual(booking.Id, other.Id);
        Assert.Equal(RoomId, booking.RoomId);
        Assert.Equal(range, booking.TimeRange);
        Assert.Equal(BookingStatus.Confirmed, booking.Status);
    }

    [Fact]
    public void Create_RejectsEmptyRoomIdentifier()
    {
        var range = TimeRange.Create(Now, Now.AddHours(1));

        var exception = Assert.Throws<ArgumentException>(() => BookingAggregate.Create(Guid.Empty, range, Now));

        Assert.Equal("roomId", exception.ParamName);
    }

    [Fact]
    public void Create_RejectsNullTimeRange()
    {
        Assert.Throws<ArgumentNullException>(() => BookingAggregate.Create(RoomId, null!, Now));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Create_ComparesStartAgainstExplicitCurrentTimeAtTickPrecision(long offsetInTicks, bool accepted)
    {
        DateTimeOffset start = Now.AddTicks(offsetInTicks);
        var range = TimeRange.Create(start, start.AddMinutes(30));

        if (accepted)
        {
            Assert.Equal(range, BookingAggregate.Create(RoomId, range, Now).TimeRange);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => BookingAggregate.Create(RoomId, range, Now));
        }
    }

    [Theory]
    [InlineData(30 * TimeSpan.TicksPerMinute - 1, false)]
    [InlineData(30 * TimeSpan.TicksPerMinute, true)]
    [InlineData(30 * TimeSpan.TicksPerMinute + 1, true)]
    [InlineData(4 * TimeSpan.TicksPerHour - 1, true)]
    [InlineData(4 * TimeSpan.TicksPerHour, true)]
    [InlineData(4 * TimeSpan.TicksPerHour + 1, false)]
    public void Create_EnforcesInclusiveDurationLimitsAtTickPrecision(long durationInTicks, bool accepted)
    {
        var range = TimeRange.Create(Now, Now.AddTicks(durationInTicks));

        if (accepted)
        {
            Assert.Equal(TimeSpan.FromTicks(durationInTicks), BookingAggregate.Create(RoomId, range, Now).TimeRange.Duration);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => BookingAggregate.Create(RoomId, range, Now));
        }
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Create_UsesInstantsAcrossDifferentCurrentTimeOffsets(int startOffsetMinutes, bool accepted)
    {
        DateTimeOffset start = Now.AddMinutes(startOffsetMinutes).ToOffset(TimeSpan.FromHours(9));
        DateTimeOffset currentTime = Now.ToOffset(TimeSpan.FromHours(-4));
        var range = TimeRange.Create(start, start.AddHours(1).ToOffset(TimeSpan.FromHours(-5)));

        if (accepted)
        {
            var booking = BookingAggregate.Create(RoomId, range, currentTime);
            Assert.Equal(TimeSpan.Zero, booking.TimeRange.Start.Offset);
            Assert.Equal(TimeSpan.Zero, booking.TimeRange.End.Offset);
        }
        else
        {
            Assert.Throws<ArgumentException>(() => BookingAggregate.Create(RoomId, range, currentTime));
        }
    }

    [Fact]
    public void Cancel_IsIdempotentAndPreservesIdentityAndBookedInterval()
    {
        var range = TimeRange.Create(Now, Now.AddHours(1));
        var booking = BookingAggregate.Create(RoomId, range, Now);
        Guid id = booking.Id;

        booking.Cancel();
        Assert.Equal(BookingStatus.Cancelled, booking.Status);

        booking.Cancel();
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(id, booking.Id);
        Assert.Equal(RoomId, booking.RoomId);
        Assert.Equal(range, booking.TimeRange);
    }

    [Theory]
    [InlineData(-60, 0, false)]
    [InlineData(60, 120, false)]
    [InlineData(0, 60, true)]
    [InlineData(-30, 30, true)]
    [InlineData(30, 90, true)]
    [InlineData(15, 45, true)]
    [InlineData(-30, 90, true)]
    public void BlocksAvailability_OnlyWhenConfirmedAndOverlapping(int startMinutes, int endMinutes, bool expected)
    {
        var booking = BookingAggregate.Create(RoomId, TimeRange.Create(Now, Now.AddHours(1)), Now);
        var requestedRange = TimeRange.Create(Now.AddMinutes(startMinutes), Now.AddMinutes(endMinutes));

        Assert.Equal(expected, booking.BlocksAvailability(requestedRange));

        booking.Cancel();
        Assert.False(booking.BlocksAvailability(requestedRange));

        booking.Cancel();
        Assert.False(booking.BlocksAvailability(requestedRange));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlocksAvailability_RejectsNullRegardlessOfStatus(bool cancelled)
    {
        var booking = BookingAggregate.Create(RoomId, TimeRange.Create(Now, Now.AddHours(1)), Now);
        if (cancelled)
        {
            booking.Cancel();
        }

        Assert.Throws<ArgumentNullException>(() => booking.BlocksAvailability(null!));
    }
}
