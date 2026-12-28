using Booking.Application.Common;
using Booking.Application.Rooms.CheckRoomAvailability;

namespace Booking.UnitTests.Application;

public sealed class CheckRoomAvailabilityTests
{
    [Theory]
    [InlineData(0, 60, false, true)]
    [InlineData(120, 180, false, true)]
    [InlineData(60, 120, false, false)]
    [InlineData(30, 90, false, false)]
    [InlineData(90, 150, false, false)]
    [InlineData(75, 105, false, false)]
    [InlineData(30, 150, false, false)]
    [InlineData(60, 120, true, true)]
    public async Task Handle_ChecksTargetedConfirmedOverlapWithHalfOpenSemantics(int existingStart, int existingEnd, bool cancelled, bool available)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.AddBooking(room.Id, existingStart, existingEnd, cancelled);
        using var source = new CancellationTokenSource();

        var result = await new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings).HandleAsync(
            new CheckRoomAvailabilityQuery(room.Id,
                TestScenario.Now.AddHours(1).ToOffset(TimeSpan.FromHours(5.5)),
                TestScenario.Now.AddHours(2).ToOffset(TimeSpan.FromHours(-4))), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(available, result.Value.IsAvailable);
        Assert.Equal(room.Id, result.Value.RoomId);
        Assert.Equal(TestScenario.Now.AddHours(1), result.Value.Start);
        Assert.Equal(TestScenario.Now.AddHours(2), result.Value.End);
        Assert.Equal(TimeSpan.Zero, result.Value.Start.Offset);
        Assert.Equal(TimeSpan.Zero, result.Value.End.Offset);
        Assert.Equal(room.Id, scenario.Bookings.LastRequestedRoomId);
        Assert.Equal(TestScenario.Now.AddHours(1), scenario.Bookings.LastRange?.Start);
        Assert.Equal(TimeSpan.Zero, scenario.Bookings.LastRange?.Start.Offset);
        Assert.Equal(TimeSpan.Zero, scenario.Bookings.LastRange?.End.Offset);
        Assert.Equal(new[] { "rooms.get", "bookings.overlap" }, scenario.Calls.Select(call => call.Operation));
        Assert.All(scenario.Calls, call => Assert.Equal(source.Token, call.Token));
    }

    [Fact]
    public async Task Handle_EmptyRoomAndOtherRoomsBookingsDoNotBlockAvailability()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.AddBooking(scenario.AddRoom().Id);
        var handler = new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings);

        var result = await handler.HandleAsync(new CheckRoomAvailabilityQuery(room.Id, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2)));

        Assert.True(result.Value.IsAvailable);
    }

    [Theory]
    [InlineData(false, ErrorCode.RoomNotFound)]
    [InlineData(true, ErrorCode.RoomInactive)]
    public async Task Handle_ReturnsRoomFailureWithoutBookingLookup(bool exists, ErrorCode expected)
    {
        var scenario = new TestScenario();
        Guid id = exists ? scenario.AddRoom(false).Id : Guid.NewGuid();

        var result = await new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new CheckRoomAvailabilityQuery(id, TestScenario.Now, TestScenario.Now.AddHours(1)));

        Assert.Equal(expected, result.Error?.Code);
        Assert.Equal("rooms.get", Assert.Single(scenario.Calls).Operation);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_RejectsInvalidIntervalsBeforeRepositoryCalls(int durationMinutes)
    {
        var scenario = new TestScenario();

        var result = await new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new CheckRoomAvailabilityQuery(Guid.NewGuid(), TestScenario.Now, TestScenario.Now.AddMinutes(durationMinutes)));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Fact]
    public async Task Handle_RejectsEmptyRoomIdBeforeRepositoryCalls()
    {
        var scenario = new TestScenario();

        var result = await new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new CheckRoomAvailabilityQuery(Guid.Empty, TestScenario.Now, TestScenario.Now.AddHours(1)));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Theory]
    [InlineData(-120, -119)]
    [InlineData(0, 300)]
    public async Task Handle_OccupancyQueryAllowsHistoricalAndNonBookableDurations(int startMinutes, int endMinutes)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();

        var result = await new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings)
            .HandleAsync(new CheckRoomAvailabilityQuery(room.Id, TestScenario.Now.AddMinutes(startMinutes), TestScenario.Now.AddMinutes(endMinutes)));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsAvailable);
    }
}
