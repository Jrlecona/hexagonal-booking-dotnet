using System.Data;
using Booking.Application.Bookings;
using Booking.Application.Common;
using Booking.Domain.Bookings;
using Booking.Domain.ValueObjects;
using Booking.Infrastructure.Persistence.Mapping;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using BookingAggregate = Booking.Domain.Bookings.Booking;

namespace Booking.Infrastructure.Persistence.Repositories;

public sealed class SqliteBookingRepository(BookingDbContext db) : IBookingRepository
{
    public async Task<BookingAggregate?> GetByIdAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var row = await SqliteContention.ExecuteAsync(() => db.Bookings.AsNoTracking().SingleOrDefaultAsync(booking => booking.Id == bookingId, cancellationToken), cancellationToken);
        return row is null ? null : PersistenceMapper.ToDomain(row);
    }

    public async Task<IReadOnlyList<BookingAggregate>> GetByRoomAsync(Guid roomId, TimeRange? range, CancellationToken cancellationToken)
    {
        var query = db.Bookings.AsNoTracking().Where(booking => booking.RoomId == roomId);
        if (range is not null)
        {
            long start = range.Start.UtcTicks;
            long end = range.End.UtcTicks;
            query = query.Where(booking => booking.StartUtcTicks < end && start < booking.EndUtcTicks);
        }

        var rows = await SqliteContention.ExecuteAsync(() => query.OrderBy(booking => booking.StartUtcTicks).ThenBy(booking => booking.Id).ToListAsync(cancellationToken), cancellationToken);
        return rows.Select(PersistenceMapper.ToDomain).ToArray();
    }

    public Task<bool> HasOverlappingConfirmedBookingAsync(Guid roomId, TimeRange range, CancellationToken cancellationToken)
    {
        long start = range.Start.UtcTicks;
        long end = range.End.UtcTicks;
        return SqliteContention.ExecuteAsync(() => db.Bookings.AsNoTracking().AnyAsync(booking => booking.RoomId == roomId && booking.Status == (int)BookingStatus.Confirmed
            && booking.StartUtcTicks < end && start < booking.EndUtcTicks, cancellationToken), cancellationToken);
    }

    public async Task<BookingCreationOutcome> AddAsync(BookingAggregate booking, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        db.RequireStandaloneWrite();
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        bool openedHere = connection.State != ConnectionState.Open;
        var row = PersistenceMapper.ToRow(booking);
        try
        {
            if (openedHere)
            {
                await db.Database.OpenConnectionAsync(cancellationToken);
            }

            // Reserve the SQLite writer BEFORE the authoritative room and overlap reads.
            await using var transaction = connection.BeginTransaction(IsolationLevel.Serializable, deferred: false);
            await using var enlistment = await db.Database.UseTransactionAsync(transaction, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            var room = await db.Rooms.AsNoTracking().SingleOrDefaultAsync(room => room.Id == booking.RoomId, cancellationToken);
            if (room is null)
            {
                return BookingCreationOutcome.RoomNotFound;
            }

            if (!room.IsActive)
            {
                return BookingCreationOutcome.RoomInactive;
            }

            if (booking.Status == BookingStatus.Confirmed
                && await HasOverlappingConfirmedBookingAsync(booking.RoomId, booking.TimeRange, cancellationToken))
            {
                return BookingCreationOutcome.Conflict;
            }

            db.Bookings.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            await transaction.CommitAsync(cancellationToken);
            return BookingCreationOutcome.Created;
        }
        catch (StorageContentionException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return BookingCreationOutcome.Contended;
        }
        catch (SqliteException exception) when (SqliteContention.IsContention(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return BookingCreationOutcome.Contended;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException sqlite && SqliteContention.IsContention(sqlite))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return BookingCreationOutcome.Contended;
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
            if (openedHere)
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }

    public async Task UpdateAsync(BookingAggregate booking, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        db.RequireStandaloneWrite();
        if (booking.Status != BookingStatus.Cancelled)
        {
            throw new ArgumentException("Only cancellation is supported by the booking update port.", nameof(booking));
        }

        // Detached domain snapshots prevent a failed write from poisoning subsequent reads.
        int count = await SqliteContention.ExecuteAsync(() => db.Bookings.Where(row => row.Id == booking.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Status, (int)BookingStatus.Cancelled), cancellationToken), cancellationToken);
        if (count != 1)
        {
            throw new InvalidOperationException("The booking to update no longer exists.");
        }
    }

}
