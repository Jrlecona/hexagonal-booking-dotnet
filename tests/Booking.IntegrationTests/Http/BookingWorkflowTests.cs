using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Booking.Application.Bookings;
using Booking.Application.Rooms;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Http;

public sealed class BookingWorkflowTests
{
    [Fact]
    public async Task SixEndpoints_CreateListCheckAndCancelIdempotentlyWithPersistedState()
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client, "  Meeting Room  ");
        var rooms = await client.GetFromJsonAsync<RoomDto[]>("/api/rooms");
        var room = Assert.Single(rooms!);
        Assert.Equal(roomId, room.Id);
        Assert.Equal("Meeting Room", room.Name);
        Assert.True(room.IsActive);
        Assert.Equal(8, room.Capacity);

        using var creation = await BookingApiFactory.BookAsync(client, roomId);
        Assert.Equal(HttpStatusCode.Created, creation.StatusCode);
        Assert.Null(creation.Headers.Location);
        using var created = JsonDocument.Parse(await creation.Content.ReadAsStringAsync());
        Guid bookingId = created.RootElement.GetProperty("id").GetGuid();
        var bookings = await client.GetFromJsonAsync<BookingDto[]>($"/api/rooms/{roomId}/bookings", BookingApiFactory.JsonOptions);
        var booking = Assert.Single(bookings!);
        Assert.Equal(bookingId, booking.Id);
        Assert.Equal(roomId, booking.RoomId);
        Assert.Equal(TimeSpan.Zero, booking.Start.Offset);
        string raw = await client.GetStringAsync($"/api/rooms/{roomId}/bookings");
        Assert.Contains(JsonSerializer.Serialize("Confirmed"), raw);
        Assert.DoesNotContain("startUtcTicks", raw);
        var occupied = await client.GetFromJsonAsync<RoomAvailabilityDto>($"/api/rooms/{roomId}/availability?{BookingApiFactory.Range(60, 120)}");
        Assert.False(occupied!.IsAvailable);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var cancellation = await client.PostAsync($"/api/bookings/{bookingId}/cancel", null);
            Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
            Assert.Equal("", await cancellation.Content.ReadAsStringAsync());
        }

        var available = await client.GetFromJsonAsync<RoomAvailabilityDto>($"/api/rooms/{roomId}/availability?{BookingApiFactory.Range(60, 120)}");
        Assert.True(available!.IsAvailable);
        Assert.Contains(JsonSerializer.Serialize("Cancelled"), await client.GetStringAsync($"/api/rooms/{roomId}/bookings"));
        using var replacement = await BookingApiFactory.BookAsync(client, roomId);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        await using var verify = factory.NewContext();
        Assert.Equal(1, await verify.Rooms.CountAsync());
        Assert.Equal(2, await verify.Bookings.CountAsync());
        Assert.Equal(1, await verify.Bookings.CountAsync(row => row.Status == 0));
        Assert.Equal(1, await verify.Bookings.CountAsync(row => row.Status == 1));
    }

    [Theory]
    [InlineData(0, 60, true)]
    [InlineData(120, 180, true)]
    [InlineData(60, 120, false)]
    [InlineData(30, 90, false)]
    [InlineData(90, 150, false)]
    [InlineData(75, 105, false)]
    [InlineData(30, 150, false)]
    public async Task ConfirmedOverlapsConflictWhileAdjacentBookingsAreAllowed(int start, int end, bool allowed)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var first = await BookingApiFactory.BookAsync(client, roomId);
        using var second = await BookingApiFactory.BookAsync(client, roomId, start, end);
        if (allowed)
        {
            Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        }
        else
        {
            await BookingApiFactory.AssertProblemAsync(second, HttpStatusCode.Conflict, "BookingConflict");
        }

        await using var verify = factory.NewContext();
        Assert.Equal(allowed ? 2 : 1, await verify.Bookings.CountAsync());
    }

    [Theory]
    [InlineData(0, 60, 0)]
    [InlineData(120, 180, 0)]
    [InlineData(75, 105, 1)]
    [InlineData(30, 90, 1)]
    [InlineData(90, 150, 1)]
    public async Task HistoryDateRange_SelectsHalfOpenOverlapsAndIncludesCancelledBookings(int start, int end, int count)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var created = await BookingApiFactory.BookAsync(client, roomId);
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Guid bookingId = body.RootElement.GetProperty("id").GetGuid();
        using var cancelled = await client.PostAsync($"/api/bookings/{bookingId}/cancel", null);
        var filtered = await client.GetFromJsonAsync<BookingDto[]>($"/api/rooms/{roomId}/bookings?{BookingApiFactory.Range(start, end)}", BookingApiFactory.JsonOptions);
        Assert.Equal(count, filtered!.Length);
        if (count > 0)
        {
            Assert.Equal(bookingId, filtered[0].Id);
        }
    }

    [Fact]
    public async Task ExplicitOffsetsAndTickPrecision_RoundTripAsUtc()
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        DateTimeOffset start = BookingApiFactory.Now.AddHours(1).AddTicks(1234).ToOffset(TimeSpan.FromHours(5.5));
        DateTimeOffset end = start.AddHours(1).ToOffset(TimeSpan.FromHours(-4));
        using var created = await client.PostAsJsonAsync("/api/bookings", new { roomId, start, end });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var bookings = await client.GetFromJsonAsync<BookingDto[]>($"/api/rooms/{roomId}/bookings", BookingApiFactory.JsonOptions);
        var booking = Assert.Single(bookings!);
        Assert.Equal(start.UtcTicks, booking.Start.UtcTicks);
        Assert.Equal(end.UtcTicks, booking.End.UtcTicks);
        Assert.Equal(TimeSpan.Zero, booking.Start.Offset);
        string query = $"start={Uri.EscapeDataString(start.ToString("O"))}&end={Uri.EscapeDataString(end.ToString("O"))}";
        var available = await client.GetFromJsonAsync<RoomAvailabilityDto>($"/api/rooms/{roomId}/availability?{query}");
        Assert.False(available!.IsAvailable);
        Assert.Equal(TimeSpan.Zero, available.Start.Offset);
    }

    [Fact]
    public async Task MissingInactiveAndUnknownResources_MapExistingApplicationErrors()
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid missing = Guid.NewGuid();
        using var missingCreation = await BookingApiFactory.BookAsync(client, missing);
        await BookingApiFactory.AssertProblemAsync(missingCreation, HttpStatusCode.NotFound, "RoomNotFound");
        using var missingHistory = await client.GetAsync($"/api/rooms/{missing}/bookings");
        await BookingApiFactory.AssertProblemAsync(missingHistory, HttpStatusCode.NotFound, "RoomNotFound");
        using var missingAvailability = await client.GetAsync($"/api/rooms/{missing}/availability?{BookingApiFactory.Range(60, 120)}");
        await BookingApiFactory.AssertProblemAsync(missingAvailability, HttpStatusCode.NotFound, "RoomNotFound");
        using var missingCancel = await client.PostAsync($"/api/bookings/{missing}/cancel", null);
        await BookingApiFactory.AssertProblemAsync(missingCancel, HttpStatusCode.NotFound, "BookingNotFound");
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        await using var db = factory.NewContext();
        await db.Rooms.Where(row => row.Id == roomId).ExecuteUpdateAsync(setters => setters.SetProperty(row => row.IsActive, false));
        using var inactiveCreation = await BookingApiFactory.BookAsync(client, roomId);
        await BookingApiFactory.AssertProblemAsync(inactiveCreation, HttpStatusCode.Conflict, "RoomInactive");
        using var inactiveAvailability = await client.GetAsync($"/api/rooms/{roomId}/availability?{BookingApiFactory.Range(60, 120)}");
        await BookingApiFactory.AssertProblemAsync(inactiveAvailability, HttpStatusCode.Conflict, "RoomInactive");
        using var inactiveHistory = await client.GetAsync($"/api/rooms/{roomId}/bookings");
        Assert.Equal(HttpStatusCode.OK, inactiveHistory.StatusCode);
    }
}
