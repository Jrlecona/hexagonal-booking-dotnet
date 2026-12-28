using Booking.Application.Bookings.CancelBooking;
using Booking.Application.Bookings.CreateBooking;
using Booking.Application.Bookings.GetBookingsByRoom;
using Booking.Application.Rooms.CheckRoomAvailability;
using Booking.Application.Rooms.CreateRoom;
using Booking.Application.Rooms.GetRooms;

namespace Booking.UnitTests.Application;

public sealed class CancellationAndFailureTests
{
    [Theory]
    [InlineData("create-room")]
    [InlineData("get-rooms")]
    [InlineData("create-booking")]
    [InlineData("cancel-booking")]
    [InlineData("get-bookings")]
    [InlineData("availability")]
    public async Task Handlers_HonorPreCancelledTokenWithoutRepositoryCalls(string operation)
    {
        var scenario = new TestScenario();
        using var source = new CancellationTokenSource();
        source.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Invoke(operation, scenario, source.Token));

        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.Empty(scenario.Calls);
        Assert.Equal(0, scenario.Clock.Reads);
    }

    [Theory]
    [InlineData("create-room")]
    [InlineData("get-rooms")]
    [InlineData("create-booking")]
    [InlineData("cancel-booking")]
    [InlineData("get-bookings")]
    [InlineData("availability")]
    public async Task Handlers_PropagateRepositoryCancellationWithoutBusinessFailure(string operation)
    {
        var scenario = new TestScenario();
        using var source = new CancellationTokenSource();
        var failure = new OperationCanceledException(source.Token);
        scenario.Rooms.Failure = failure;
        scenario.Bookings.Failure = failure;

        var actual = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Invoke(operation, scenario, source.Token));

        Assert.Same(failure, actual);
        Assert.Equal(source.Token, Assert.Single(scenario.Calls).Token);
    }

    [Theory]
    [InlineData("create-room")]
    [InlineData("get-rooms")]
    [InlineData("create-booking")]
    [InlineData("cancel-booking")]
    [InlineData("get-bookings")]
    [InlineData("availability")]
    public async Task Handlers_DoNotHideUnexpectedRepositoryFailures(string operation)
    {
        var scenario = new TestScenario();
        var failure = new InvalidOperationException("Adapter unavailable");
        scenario.Rooms.Failure = failure;
        scenario.Bookings.Failure = failure;

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => Invoke(operation, scenario, CancellationToken.None));

        Assert.Same(failure, actual);
        Assert.Single(scenario.Calls);
    }

    private static Task Invoke(string operation, TestScenario scenario, CancellationToken token)
    {
        Guid id = Guid.NewGuid();
        return operation switch
        {
            "create-room" => new CreateRoomHandler(scenario.Rooms).HandleAsync(new CreateRoomCommand("Room", 8), token),
            "get-rooms" => new GetRoomsHandler(scenario.Rooms).HandleAsync(new GetRoomsQuery(), token),
            "create-booking" => new CreateBookingHandler(scenario.Rooms, scenario.Bookings, scenario.Clock)
                .HandleAsync(new CreateBookingCommand(id, TestScenario.Now, TestScenario.Now.AddHours(1)), token),
            "cancel-booking" => new CancelBookingHandler(scenario.Bookings).HandleAsync(new CancelBookingCommand(id), token),
            "get-bookings" => new GetBookingsByRoomHandler(scenario.Rooms, scenario.Bookings).HandleAsync(new GetBookingsByRoomQuery(id), token),
            "availability" => new CheckRoomAvailabilityHandler(scenario.Rooms, scenario.Bookings)
                .HandleAsync(new CheckRoomAvailabilityQuery(id, TestScenario.Now, TestScenario.Now.AddHours(1)), token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
    }
}
