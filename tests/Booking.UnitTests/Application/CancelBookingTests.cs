using Booking.Application.Bookings.CancelBooking;
using Booking.Application.Common;
using Booking.Domain.Bookings;

namespace Booking.UnitTests.Application;

public sealed class CancelBookingTests
{
    [Fact]
    public async Task Handle_CancelsAndPersistsOnceThenSucceedsWithoutAnotherWrite()
    {
        var scenario = new TestScenario();
        var booking = scenario.AddBooking(scenario.AddRoom().Id);
        using var source = new CancellationTokenSource();
        var handler = new CancelBookingHandler(scenario.Bookings);
        var command = new CancelBookingCommand(booking.Id);

        var first = await handler.HandleAsync(command, source.Token);
        var second = await handler.HandleAsync(command, source.Token);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal(BookingStatus.Cancelled, first.Value.Status);
        Assert.Equal(booking.Id, first.Value.Id);
        Assert.Equal(booking.RoomId, first.Value.RoomId);
        Assert.Equal(booking.TimeRange.Start, first.Value.Start);
        Assert.Equal(booking.TimeRange.End, first.Value.End);
        Assert.Equal(booking.Id, scenario.Bookings.LastRequestedBookingId);
        Assert.Equal(new[] { "bookings.get", "bookings.update", "bookings.get" }, scenario.Calls.Select(call => call.Operation));
        Assert.All(scenario.Calls, call => Assert.Equal(source.Token, call.Token));
    }

    [Fact]
    public async Task Handle_AlreadyCancelledBookingDoesNotWrite()
    {
        var scenario = new TestScenario();
        var booking = scenario.AddBooking(Guid.NewGuid(), cancelled: true);

        var result = await new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(booking.Id));

        Assert.True(result.IsSuccess);
        Assert.Equal(BookingStatus.Cancelled, result.Value.Status);
        Assert.Equal("bookings.get", Assert.Single(scenario.Calls).Operation);
    }

    [Fact]
    public async Task Handle_MissingBookingReturnsNotFoundWithoutWrite()
    {
        var scenario = new TestScenario();

        var result = await new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(Guid.NewGuid()));

        Assert.Equal(ErrorCode.BookingNotFound, result.Error?.Code);
        Assert.Equal("bookings.get", Assert.Single(scenario.Calls).Operation);
    }

    [Fact]
    public async Task Handle_EmptyIdentifierReturnsValidationWithoutRepositoryCalls()
    {
        var scenario = new TestScenario();

        var result = await new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(Guid.Empty));

        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.Empty(scenario.Calls);
    }

    [Fact]
    public async Task Handle_DoesNotMutateOrWriteIfCancelledAfterLoadingBooking()
    {
        var scenario = new TestScenario();
        var booking = scenario.AddBooking(Guid.NewGuid());
        using var source = new CancellationTokenSource();
        scenario.Bookings.AfterGetById = source.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(booking.Id), source.Token));

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(new RepositoryCall("bookings.get", source.Token), Assert.Single(scenario.Calls));
    }

    [Fact]
    public async Task Handle_DoesNotReportSuccessfulCancellationWhenUpdateFails()
    {
        var scenario = new TestScenario();
        var booking = scenario.AddBooking(Guid.NewGuid());
        var failure = new InvalidOperationException("Write failed");
        scenario.Bookings.WriteFailure = failure;

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(booking.Id)));

        Assert.Same(failure, actual);
        Assert.Equal(new[] { "bookings.get", "bookings.update" }, scenario.Calls.Select(call => call.Operation));
    }
}
