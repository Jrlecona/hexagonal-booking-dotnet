using Booking.Application.Bookings.CreateBooking;
using Booking.Application.Common;
using Booking.Domain.Bookings;

namespace Booking.UnitTests.Application;

public sealed class CreateBookingTests
{
    [Fact]
    public async Task Handle_ValidatesRoomChecksTargetedOverlapAndPersistsConfirmedUtcBooking()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        using var source = new CancellationTokenSource();
        var command = new CreateBookingCommand(room.Id,
            TestScenario.Now.AddHours(1).ToOffset(TimeSpan.FromHours(5)),
            TestScenario.Now.AddHours(2).ToOffset(TimeSpan.FromHours(-4)));

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(command, source.Token);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(scenario.Bookings.Items);
        Assert.Equal(saved.Id, result.Value);
        Assert.Equal(room.Id, saved.RoomId);
        Assert.Equal(room.Id, scenario.Rooms.LastRequestedId);
        Assert.Equal(room.Id, scenario.Bookings.LastRequestedRoomId);
        Assert.Equal(saved.TimeRange, scenario.Bookings.LastRange);
        Assert.Equal(TimeSpan.Zero, saved.TimeRange.Start.Offset);
        Assert.Equal(TimeSpan.Zero, saved.TimeRange.End.Offset);
        Assert.Equal(BookingStatus.Confirmed, saved.Status);
        Assert.Equal(1, scenario.Clock.Reads);
        Assert.Equal(new[] { "rooms.get", "bookings.overlap", "bookings.add" }, scenario.Calls.Select(call => call.Operation));
        Assert.All(scenario.Calls, call => Assert.Equal(source.Token, call.Token));
    }

    [Theory]
    [InlineData(-1, 60)]
    [InlineData(60, 60)]
    [InlineData(60, 59)]
    [InlineData(60, 89)]
    [InlineData(60, 301)]
    public async Task Handle_ReturnsValidationForInvalidIntervalsWithoutRepositoryCalls(int startMinutes, int endMinutes)
    {
        var scenario = new TestScenario();
        var command = new CreateBookingCommand(Guid.NewGuid(), TestScenario.Now.AddMinutes(startMinutes), TestScenario.Now.AddMinutes(endMinutes));

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock).HandleAsync(command);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Fact]
    public async Task Handle_RejectsEmptyRoomIdBeforeRepositoryCalls()
    {
        var scenario = new TestScenario();
        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(Guid.Empty, TestScenario.Now, TestScenario.Now.AddHours(1)));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(240)]
    public async Task Handle_AcceptsStartExactlyNowAndInclusiveDurationBounds(int durationMinutes)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddMinutes(durationMinutes)));

        Assert.True(result.IsSuccess);
        Assert.Equal(TimeSpan.FromMinutes(durationMinutes), Assert.Single(scenario.Bookings.Items).TimeRange.Duration);
    }

    [Fact]
    public async Task Handle_UsesInjectedCurrentTimeRatherThanSystemClock()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.Clock.Now = TestScenario.Now.AddTicks(1);

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddHours(1)));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
        Assert.Equal(1, scenario.Clock.Reads);
    }

    [Theory]
    [InlineData(false, ErrorCode.RoomNotFound)]
    [InlineData(true, ErrorCode.RoomInactive)]
    public async Task Handle_ReturnsRoomFailureWithoutCheckingOrWritingBookings(bool exists, ErrorCode expected)
    {
        var scenario = new TestScenario();
        Guid roomId = exists ? scenario.AddRoom(false).Id : Guid.NewGuid();

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(roomId, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2)));

        Assert.Equal(expected, result.Error?.Code);
        Assert.Equal("rooms.get", Assert.Single(scenario.Calls).Operation);
        Assert.Empty(scenario.Bookings.Items);
    }

    [Theory]
    [InlineData(0, 60, false, true)]
    [InlineData(120, 180, false, true)]
    [InlineData(60, 120, false, false)]
    [InlineData(30, 90, false, false)]
    [InlineData(90, 150, false, false)]
    [InlineData(75, 105, false, false)]
    [InlineData(30, 150, false, false)]
    [InlineData(60, 120, true, true)]
    public async Task Handle_RespectsHalfOpenOverlapAndIgnoresCancelledBookings(int existingStart, int existingEnd, bool cancelled, bool succeeds)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.AddBooking(room.Id, existingStart, existingEnd, cancelled);

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2)));

        Assert.Equal(succeeds, result.IsSuccess);
        Assert.Equal(succeeds ? null : ErrorCode.BookingConflict, result.Error?.Code);
        Assert.Equal(succeeds ? 2 : 1, scenario.Bookings.Items.Count);
        Assert.DoesNotContain(scenario.Calls, call => call.Operation == "bookings.list");
        Assert.Equal(succeeds, scenario.Calls.Any(call => call.Operation == "bookings.add"));
    }

    [Fact]
    public async Task Handle_DoesNotTreatAnotherRoomsBookingAsConflict()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.AddBooking(scenario.AddRoom().Id);

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2)));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_DoesNotPersistIfCancelledDuringOverlapCheck()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        using var source = new CancellationTokenSource();
        scenario.Bookings.AfterOverlapCheck = source.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
                .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2)), source.Token));

        Assert.Empty(scenario.Bookings.Items);
        Assert.Equal(new[] { "rooms.get", "bookings.overlap" }, scenario.Calls.Select(call => call.Operation));
    }

    [Fact]
    public async Task Handle_DoesNotPersistWhenConflictLookupFails()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.Bookings.Failure = new InvalidOperationException("Adapter unavailable");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
                .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now.AddHours(1), TestScenario.Now.AddHours(2))));

        Assert.Empty(scenario.Bookings.Items);
        Assert.DoesNotContain(scenario.Calls, call => call.Operation == "bookings.add");
    }

    [Fact]
    public async Task Handle_DoesNotConvertTimeProviderFailureIntoValidation()
    {
        var scenario = new TestScenario();
        var failure = new ArgumentException("Clock configuration failure");
        var clock = new FailingTimeProvider(failure);

        var actual = await Assert.ThrowsAsync<ArgumentException>(() =>
            new CreateBookingHandler(scenario.Rooms, scenario.Bookings, clock)
                .HandleAsync(new CreateBookingCommand(Guid.NewGuid(), TestScenario.Now, TestScenario.Now.AddHours(1))));

        Assert.Same(failure, actual);
        Assert.Empty(scenario.Calls);
    }

    private sealed class FailingTimeProvider(Exception failure) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => throw failure;
    }

    [Fact]
    public async Task Handle_DoesNotReportSuccessWhenPersistenceFails()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        var failure = new InvalidOperationException("Write failed");
        scenario.Bookings.WriteFailure = failure;

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
                .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddHours(1))));

        Assert.Same(failure, actual);
        Assert.Empty(scenario.Bookings.Items);
        Assert.Equal(new[] { "rooms.get", "bookings.overlap", "bookings.add" }, scenario.Calls.Select(call => call.Operation));
    }
}
