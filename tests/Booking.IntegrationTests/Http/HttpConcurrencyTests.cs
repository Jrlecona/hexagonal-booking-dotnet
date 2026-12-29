using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Http;

public sealed class HttpConcurrencyTests
{
    [Theory]
    [InlineData(60, 120, false)]
    [InlineData(90, 150, false)]
    [InlineData(120, 180, true)]
    public async Task ConcurrentRequests_UseIndependentScopesAndCannotPersistConfirmedOverlaps(int start, int end, bool bothAllowed)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        factory.Scopes.Contexts.Clear();
        factory.Scopes.Connections.Clear();
        using var barrier = new Barrier(2);
        Task<HttpResponseMessage> Attempt(int from, int to) => Task.Factory.StartNew(async () =>
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(10)));
            return await BookingApiFactory.BookAsync(client, roomId, from, to);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        var responses = await Task.WhenAll(Attempt(60, 120), Attempt(start, end)).WaitAsync(TimeSpan.FromSeconds(15));
        try
        {
            Assert.Equal(2, factory.Scopes.Contexts.Count);
            Assert.Equal(2, factory.Scopes.Connections.Count);
            Assert.Equal(bothAllowed ? 2 : 1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
            if (!bothAllowed)
            {
                var conflict = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.Created);
                await BookingApiFactory.AssertProblemAsync(conflict, HttpStatusCode.Conflict, "BookingConflict");
            }

            await using var verify = factory.NewContext();
            var rows = await verify.Bookings.OrderBy(row => row.StartUtcTicks).ToListAsync();
            Assert.Equal(bothAllowed ? 2 : 1, rows.Count);
            Assert.All(rows, row => Assert.Equal(0, row.Status));
            if (bothAllowed)
            {
                Assert.True(rows[0].EndUtcTicks <= rows[1].StartUtcTicks);
            }
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TemporaryWriterContention_MapsTo503WithoutCreatingBooking()
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        await using var blocker = new SqliteConnection(factory.ConnectionString);
        await blocker.OpenAsync();
        await using var transaction = blocker.BeginTransaction(deferred: false);

        using var response = await BookingApiFactory.BookAsync(client, roomId);

        await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable, "StorageContention");
        await transaction.RollbackAsync();
        await using var verify = factory.NewContext();
        Assert.Empty(await verify.Bookings.ToListAsync());
    }
    [Theory]
    [InlineData("create-room")]
    [InlineData("cancel-booking")]
    [InlineData("get-rooms")]
    public async Task ContentionOutsideProtectedInsert_AlsoMapsTo503WithoutChangingState(string operation)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var creation = await BookingApiFactory.BookAsync(client, roomId);
        using var body = JsonDocument.Parse(await creation.Content.ReadAsStringAsync());
        Guid bookingId = body.RootElement.GetProperty("id").GetGuid();
        await using var blocker = new SqliteConnection(factory.ConnectionString);
        await blocker.OpenAsync();
        await using var transactionCommand = blocker.CreateCommand();
        if (operation == "get-rooms")
        {
            // WAL permits readers during a writer transaction; rollback journaling creates genuine read contention.
            transactionCommand.CommandText = "PRAGMA journal_mode=DELETE";
            await transactionCommand.ExecuteScalarAsync();
        }

        transactionCommand.CommandText = operation == "get-rooms" ? "BEGIN EXCLUSIVE" : "BEGIN IMMEDIATE";
        await transactionCommand.ExecuteNonQueryAsync();
        try
        {
            using var response = operation switch
            {
                "create-room" => await client.PostAsJsonAsync("/api/rooms", new { name = "Second room", capacity = 4 }),
                "cancel-booking" => await client.PostAsync($"/api/bookings/{bookingId}/cancel", null),
                _ => await client.GetAsync("/api/rooms")
            };
            await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable, "StorageContention");
        }
        finally
        {
            transactionCommand.CommandText = "ROLLBACK";
            await transactionCommand.ExecuteNonQueryAsync();
        }

        await using var verify = factory.NewContext();
        Assert.Equal(1, await verify.Rooms.CountAsync());
        Assert.Equal(0, (await verify.Bookings.SingleAsync()).Status);
    }

}
