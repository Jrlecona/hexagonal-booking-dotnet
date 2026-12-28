using Booking.Application.Bookings;
using Booking.Application.Rooms;
using Booking.Infrastructure.Persistence;
using Booking.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Booking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var connection = new SqliteConnectionStringBuilder(connectionString) { ForeignKeys = true, DefaultTimeout = 2 };
        services.AddDbContext<BookingDbContext>(options => options.UseSqlite(connection.ToString(), sqlite => sqlite.CommandTimeout(2)));
        services.AddScoped<IRoomRepository, SqliteRoomRepository>();
        services.AddScoped<IBookingRepository, SqliteBookingRepository>();
        return services;
    }
}
