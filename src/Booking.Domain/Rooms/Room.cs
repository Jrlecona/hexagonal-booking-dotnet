namespace Booking.Domain.Rooms;

public sealed class Room
{
    private Room(Guid id, string name, int capacity)
    {
        Id = id;
        Name = name;
        Capacity = capacity;
        IsActive = true;
    }

    public Guid Id { get; }
    public string Name { get; }
    public int Capacity { get; }
    public bool IsActive { get; private set; }

    public static Room Create(string name, int capacity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        return new Room(Guid.NewGuid(), name.Trim(), capacity);
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
