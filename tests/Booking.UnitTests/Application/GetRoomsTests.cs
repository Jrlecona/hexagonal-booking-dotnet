using Booking.Application.Rooms.GetRooms;

namespace Booking.UnitTests.Application;

public sealed class GetRoomsTests
{
    [Fact]
    public async Task Handle_MapsAllRoomsToOrderedDtoSnapshotsIncludingInactiveRooms()
    {
        var scenario = new TestScenario();
        var inactive = scenario.AddRoom(false, "Zeta");
        var active = scenario.AddRoom(true, "Alpha");
        var sameName = scenario.AddRoom(true, "Alpha");
        using var source = new CancellationTokenSource();

        var result = await new GetRoomsHandler(scenario.Rooms).HandleAsync(new GetRoomsQuery(), source.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(scenario.Rooms.Items.OrderBy(room => room.Name, StringComparer.Ordinal).ThenBy(room => room.Id)
            .Select(room => room.Id), result.Value.Select(room => room.Id));
        var dto = Assert.Single(result.Value, room => room.Id == inactive.Id);
        Assert.Equal("Zeta", dto.Name);
        Assert.Equal(8, dto.Capacity);
        Assert.False(dto.IsActive);
        inactive.Activate();
        Assert.False(dto.IsActive);
        Assert.Contains(result.Value, room => room.Id == active.Id && room.IsActive);
        Assert.Contains(result.Value, room => room.Id == sameName.Id);
        Assert.Equal(new RepositoryCall("rooms.list", source.Token), Assert.Single(scenario.Calls));
    }

    [Fact]
    public async Task Handle_ReturnsEmptyListWhenThereAreNoRooms()
    {
        var scenario = new TestScenario();

        var result = await new GetRoomsHandler(scenario.Rooms).HandleAsync(new GetRoomsQuery());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }
}
