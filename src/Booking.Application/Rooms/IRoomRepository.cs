using Booking.Domain.Rooms;

namespace Booking.Application.Rooms;

public interface IRoomRepository
{
    Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken cancellationToken);
    Task AddAsync(Room room, CancellationToken cancellationToken);
}
