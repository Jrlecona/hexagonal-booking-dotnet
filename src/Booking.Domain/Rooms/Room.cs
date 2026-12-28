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
        return Restore(Guid.NewGuid(), name, capacity, true);
    }

    public static Room Restore(Guid id, string name, int capacity, bool isActive)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Room identifier must not be empty.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        return new Room(id, name.Trim(), capacity) { IsActive = isActive };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
