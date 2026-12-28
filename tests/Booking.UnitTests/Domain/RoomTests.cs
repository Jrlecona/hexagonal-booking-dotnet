using Booking.Domain.Rooms;

namespace Booking.UnitTests.Domain;

public sealed class RoomTests
{
    [Fact]
    public void Create_ProducesActiveRoomWithUniqueIdentityAndTrimmedName()
    {
        var room = Room.Create("  Board Room  ", 8);
        var other = Room.Create("Board Room", 8);

        Assert.NotEqual(Guid.Empty, room.Id);
        Assert.NotEqual(room.Id, other.Id);
        Assert.Equal("Board Room", room.Name);
        Assert.Equal(8, room.Capacity);
        Assert.True(room.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void Create_RejectsMissingName(string? name)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() => Room.Create(name!, 8));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Create_RejectsNonPositiveCapacity(int capacity)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => Room.Create("Board Room", capacity));

        Assert.Equal("capacity", exception.ParamName);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Create_AcceptsPositiveCapacity(int capacity)
    {
        Assert.Equal(capacity, Room.Create("Board Room", capacity).Capacity);
    }

    [Fact]
    public void ActivationLifecycle_IsIdempotentAndPreservesRoomDetails()
    {
        var room = Room.Create("Board Room", 8);
        Guid id = room.Id;

        room.Activate();
        Assert.True(room.IsActive);

        room.Deactivate();
        room.Deactivate();
        Assert.False(room.IsActive);

        room.Activate();
        room.Activate();
        Assert.True(room.IsActive);
        Assert.Equal(id, room.Id);
        Assert.Equal("Board Room", room.Name);
        Assert.Equal(8, room.Capacity);
    }
}
