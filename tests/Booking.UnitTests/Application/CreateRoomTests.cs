using Booking.Application.Common;
using Booking.Application.Rooms.CreateRoom;

namespace Booking.UnitTests.Application;

public sealed class CreateRoomTests
{
    [Fact]
    public async Task Handle_CreatesActiveRoomAndPersistsOnceWithCallerToken()
    {
        var scenario = new TestScenario();
        using var source = new CancellationTokenSource();
        var handler = new CreateRoomHandler(scenario.Rooms);

        var result = await handler.HandleAsync(new CreateRoomCommand("  Meeting Room  ", 12), source.Token);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(scenario.Rooms.Items);
        Assert.Equal(saved.Id, result.Value);
        Assert.Equal("Meeting Room", saved.Name);
        Assert.Equal(12, saved.Capacity);
        Assert.True(saved.IsActive);
        Assert.Equal(new RepositoryCall("rooms.add", source.Token), Assert.Single(scenario.Calls));
    }

    [Theory]
    [InlineData(null, 8)]
    [InlineData("", 8)]
    [InlineData(" ", 8)]
    [InlineData("Room", 0)]
    [InlineData("Room", -1)]
    public async Task Handle_ConvertsDomainValidationWithoutPersistence(string? name, int capacity)
    {
        var scenario = new TestScenario();

        var result = await new CreateRoomHandler(scenario.Rooms).HandleAsync(new CreateRoomCommand(name!, capacity));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.Validation, result.Error?.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Error?.Message));
        Assert.Empty(scenario.Calls);
        Assert.Empty(scenario.Rooms.Items);
    }

    [Fact]
    public async Task Handle_DoesNotConvertRepositoryArgumentExceptionIntoBusinessFailure()
    {
        var scenario = new TestScenario();
        var failure = new ArgumentException("Adapter failure");
        scenario.Rooms.Failure = failure;

        var actual = await Assert.ThrowsAsync<ArgumentException>(() =>
            new CreateRoomHandler(scenario.Rooms).HandleAsync(new CreateRoomCommand("Room", 1)));

        Assert.Same(failure, actual);
        Assert.Empty(scenario.Rooms.Items);
    }
}
