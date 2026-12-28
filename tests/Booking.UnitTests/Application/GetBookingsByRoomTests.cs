using Booking.Application.Bookings.GetBookingsByRoom;
using Booking.Application.Common;
using Booking.Domain.Bookings;

namespace Booking.UnitTests.Application;

public sealed class GetBookingsByRoomTests
{
    [Fact]
    public async Task Handle_ReturnsRoomHistoryIncludingCancelledBookingsAndInactiveRoomsAsOrderedSnapshots()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom(false);
        var later = scenario.AddBooking(room.Id, 120, 180);
        var earlier = scenario.AddBooking(room.Id, 0, 60, true);
        var sameStart = scenario.AddBooking(room.Id, 0, 60);
        scenario.AddBooking(scenario.AddRoom().Id);
        using var source = new CancellationTokenSource();

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new GetBookingsByRoomQuery(room.Id), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { earlier, sameStart, later }.OrderBy(booking => booking.TimeRange.Start).ThenBy(booking => booking.Id)
            .Select(booking => booking.Id), result.Value.Select(booking => booking.Id));
        Assert.Equal(BookingStatus.Cancelled, Assert.Single(result.Value, booking => booking.Id == earlier.Id).Status);
        var laterDto = Assert.Single(result.Value, booking => booking.Id == later.Id);
        Assert.Equal(room.Id, laterDto.RoomId);
        Assert.Equal(later.TimeRange.Start, laterDto.Start);
        Assert.Equal(later.TimeRange.End, laterDto.End);
        later.Cancel();
        Assert.Equal(BookingStatus.Confirmed, laterDto.Status);
        Assert.Null(scenario.Bookings.LastRange);
        Assert.Equal(room.Id, scenario.Bookings.LastRequestedRoomId);
        Assert.Equal(new[] { "rooms.get", "bookings.list" }, scenario.Calls.Select(call => call.Operation));
        Assert.All(scenario.Calls, call => Assert.Equal(source.Token, call.Token));
    }

    [Theory]
    [InlineData(0, 60, false)]
    [InlineData(120, 180, false)]
    [InlineData(60, 120, true)]
    [InlineData(30, 90, true)]
    [InlineData(90, 150, true)]
    [InlineData(75, 105, true)]
    [InlineData(30, 150, true)]
    public async Task Handle_DateFilterUsesOverlapRatherThanContainmentAndNormalizesUtc(int bookingStart, int bookingEnd, bool included)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        var booking = scenario.AddBooking(room.Id, bookingStart, bookingEnd, true);
        var query = new GetBookingsByRoomQuery(room.Id,
            TestScenario.Now.AddHours(1).ToOffset(TimeSpan.FromHours(5)),
            TestScenario.Now.AddHours(2).ToOffset(TimeSpan.FromHours(-4)));

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings).HandleAsync(query);

        Assert.True(result.IsSuccess);
        Assert.Equal(included ? new[] { booking.Id } : Array.Empty<Guid>(), result.Value.Select(item => item.Id));
        Assert.Equal(TestScenario.Now.AddHours(1), scenario.Bookings.LastRange?.Start);
        Assert.Equal(TimeSpan.Zero, scenario.Bookings.LastRange?.Start.Offset);
        Assert.Equal(TimeSpan.Zero, scenario.Bookings.LastRange?.End.Offset);
    }

    [Fact]
    public async Task Handle_ReturnsEmptyHistoryForExistingRoom()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new GetBookingsByRoomQuery(room.Id));

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_MissingRoomReturnsNotFoundWithoutBookingQuery()
    {
        var scenario = new TestScenario();

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new GetBookingsByRoomQuery(Guid.NewGuid()));

        Assert.Equal(ErrorCode.RoomNotFound, result.Error?.Code);
        Assert.Equal("rooms.get", Assert.Single(scenario.Calls).Operation);
    }

    [Theory]
    [InlineData(null, 120)]
    [InlineData(60, null)]
    [InlineData(60, 60)]
    [InlineData(60, 30)]
    public async Task Handle_RejectsPartialOrInvalidDateFilterBeforeRepositoryCalls(int? startMinutes, int? endMinutes)
    {
        var scenario = new TestScenario();
        var query = new GetBookingsByRoomQuery(Guid.NewGuid(),
            startMinutes.HasValue ? TestScenario.Now.AddMinutes(startMinutes.Value) : null,
            endMinutes.HasValue ? TestScenario.Now.AddMinutes(endMinutes.Value) : null);

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings).HandleAsync(query);

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Fact]
    public async Task Handle_RejectsEmptyRoomIdBeforeRepositoryCalls()
    {
        var scenario = new TestScenario();

        var result = await new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new GetBookingsByRoomQuery(Guid.Empty));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }
}
