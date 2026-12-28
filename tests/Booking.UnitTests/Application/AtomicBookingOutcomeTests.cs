using Booking.Application.Bookings;
using Booking.Application.Bookings.CreateBooking;
using Booking.Application.Common;

namespace Booking.UnitTests.Application;

public sealed class AtomicBookingOutcomeTests
{
    [Theory]
    [InlineData(BookingCreationOutcome.Conflict, ErrorCode.BookingConflict)]
    [InlineData(BookingCreationOutcome.RoomNotFound, ErrorCode.RoomNotFound)]
    [InlineData(BookingCreationOutcome.RoomInactive, ErrorCode.RoomInactive)]
    [InlineData(BookingCreationOutcome.Contended, ErrorCode.StorageContention)]
    public async Task AuthoritativeWriteRejection_OverridesSuccessfulPrechecks(BookingCreationOutcome outcome, ErrorCode expected)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.Bookings.AddOutcome = outcome;

        var result = await new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddHours(1)));

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error?.Code);
        Assert.Empty(scenario.Bookings.Items);
        Assert.Equal(new[] { "rooms.get", "bookings.overlap", "bookings.add" }, scenario.Calls.Select(call => call.Operation));
    }

    [Theory]
    [InlineData("commit")]
    [InlineData("fault")]
    [InlineData("cancel")]
    public async Task Handler_AwaitsActualWriteCompletionAndPropagatesAsynchronousFailure(string completion)
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        using var source = new CancellationTokenSource();
        var pending = new TaskCompletionSource<BookingCreationOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        scenario.Bookings.PendingAdd = pending;
        var handling = new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
            .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddHours(1)), source.Token);

        Assert.False(handling.IsCompleted);
        Assert.Equal(source.Token, scenario.Calls.Last().Token);
        if (completion == "commit")
        {
            pending.SetResult(BookingCreationOutcome.Created);
            Assert.True((await handling).IsSuccess);
        }
        else if (completion == "fault")
        {
            var failure = new InvalidOperationException("Asynchronous write failure");
            pending.SetException(failure);
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => handling));
        }
        else
        {
            source.Cancel();
            pending.SetCanceled(source.Token);
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => handling);
            Assert.Equal(source.Token, exception.CancellationToken);
        }
    }

    [Fact]
    public async Task UnknownWriteOutcome_IsAnUnexpectedAdapterFailure()
    {
        var scenario = new TestScenario();
        var room = scenario.AddRoom();
        scenario.Bookings.AddOutcome = (BookingCreationOutcome)999;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
                .HandleAsync(new CreateBookingCommand(room.Id, TestScenario.Now, TestScenario.Now.AddHours(1))));
    }
}
