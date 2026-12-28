using Booking.Application.Rooms;
using Booking.Domain.Rooms;
using Booking.Infrastructure.Persistence.Mapping;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure.Persistence.Repositories;

public sealed class SqliteRoomRepository(BookingDbContext db) : IRoomRepository
{
    public async Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken)
    {
        var row = await db.Rooms.AsNoTracking().SingleOrDefaultAsync(room => room.Id == roomId, cancellationToken);
        return row is null ? null : PersistenceMapper.ToDomain(row);
    }

    public async Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Rooms.AsNoTracking().OrderBy(room => room.Name).ThenBy(room => room.Id).ToListAsync(cancellationToken);
        return rows.Select(PersistenceMapper.ToDomain).ToArray();
    }

    public async Task AddAsync(Room room, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        db.RequireStandaloneWrite();
        var row = PersistenceMapper.ToRow(room);
        db.Rooms.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
        }
    }
}
