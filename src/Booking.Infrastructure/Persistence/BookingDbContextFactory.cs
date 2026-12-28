using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Booking.Infrastructure.Persistence;

public sealed class BookingDbContextFactory : IDesignTimeDbContextFactory<BookingDbContext>
{
    public BookingDbContext CreateDbContext(string[] args)
    {
        string configured = Environment.GetEnvironmentVariable("BOOKING_CONNECTION_STRING") ?? "Data Source=booking.db";
        var connection = new SqliteConnectionStringBuilder(configured) { ForeignKeys = true, DefaultTimeout = 2 };
        var options = new DbContextOptionsBuilder<BookingDbContext>()
            .UseSqlite(connection.ToString(), sqlite => sqlite.CommandTimeout(2)).Options;
        return new BookingDbContext(options);
    }
}
