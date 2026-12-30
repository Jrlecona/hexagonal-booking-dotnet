using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Http;

public sealed class ProblemDetailsContractTests
{
    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    [InlineData("application/xml")]
    public async Task EveryErrorPath_UsesTheSameSafeJsonContractRegardlessOfAccept(string accept)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        client.DefaultRequestHeaders.Accept.ParseAdd(accept);
        using var unknown = await client.GetAsync("/unknown");
        await AssertContract(unknown, HttpStatusCode.NotFound, "HttpError");
        using var method = await client.PutAsync("/api/rooms", null);
        await AssertContract(method, HttpStatusCode.MethodNotAllowed, "HttpError");
        Assert.Contains("GET", method.Content.Headers.Allow);
        using var malformedBody = new StringContent("{}", Encoding.UTF8, "application/json");
        using var malformed = await client.PostAsync("/api/rooms", malformedBody);
        await AssertContract(malformed, HttpStatusCode.BadRequest, "Validation");
        using var plainBody = new StringContent("not-json", Encoding.UTF8, "text/plain");
        using var media = await client.PostAsync("/api/rooms", plainBody);
        await AssertContract(media, HttpStatusCode.UnsupportedMediaType, "Validation");
        using var invalid = await client.PostAsJsonAsync("/api/rooms", new { name = " ", capacity = 0 });
        await AssertContract(invalid, HttpStatusCode.BadRequest, "Validation");
        using var missing = await client.GetAsync($"/api/rooms/{Guid.NewGuid()}/bookings");
        await AssertContract(missing, HttpStatusCode.NotFound, "RoomNotFound");

        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var booking = await BookingApiFactory.BookAsync(client, roomId);
        using var overlap = await BookingApiFactory.BookAsync(client, roomId);
        await AssertContract(overlap, HttpStatusCode.Conflict, "BookingConflict");
        await using (var blocker = new SqliteConnection(factory.ConnectionString))
        {
            await blocker.OpenAsync();
            await using var transaction = blocker.BeginTransaction(deferred: false);
            using var busy = await BookingApiFactory.BookAsync(client, roomId, 120, 180);
            await AssertContract(busy, HttpStatusCode.ServiceUnavailable, "StorageContention");
            await transaction.RollbackAsync();
        }

        await using (var db = factory.NewContext())
        {
            await db.Rooms.Where(room => room.Id == roomId).ExecuteUpdateAsync(setters => setters.SetProperty(room => room.IsActive, false));
        }

        using var inactive = await client.GetAsync($"/api/rooms/{roomId}/availability?{BookingApiFactory.Range(60, 120)}");
        await AssertContract(inactive, HttpStatusCode.Conflict, "RoomInactive");

        await using var emptyFactory = await BookingApiFactory.CreateAsync(migrate: false);
        using var emptyClient = emptyFactory.NewClient();
        emptyClient.DefaultRequestHeaders.Accept.ParseAdd(accept);
        using var technical = await emptyClient.GetAsync("/api/rooms");
        await AssertContract(technical, HttpStatusCode.InternalServerError, "UnexpectedError");
        string body = await technical.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SQLite", body);
        Assert.DoesNotContain(emptyFactory.DatabasePath, body);
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task AssertContract(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        await BookingApiFactory.AssertProblemAsync(response, status, code);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.StartsWith("/", json.RootElement.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("type").GetString()));
    }
}
