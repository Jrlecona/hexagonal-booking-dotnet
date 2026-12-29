using Booking.Application.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.Infrastructure.Persistence;

internal static class SqliteContention
{
    public static bool IsContention(SqliteException exception) => exception.SqliteErrorCode is 5 or 6;

    public static async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        try
        {
            return await operation();
        }
        catch (SqliteException exception) when (IsContention(exception))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new StorageContentionException(exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException sqlite && IsContention(sqlite))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new StorageContentionException(exception);
        }
    }
}
