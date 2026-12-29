using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Http;

public sealed class RequestValidationTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{broken")]
    [InlineData("""{"name":null,"capacity":8}""")]
    [InlineData("""{"name":"","capacity":8}""")]
    [InlineData("""{"name":" ","capacity":8}""")]
    [InlineData("""{"name":"Room"}""")]
    [InlineData("""{"name":"Room","capacity":0}""")]
    [InlineData("""{"name":"Room","capacity":-1}""")]
    [InlineData("""{"name":"Room","capacity":"8"}""")]
    public async Task InvalidRoomBodies_ReturnValidationProblemAndPersistNothing(string body)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/rooms", content);

        await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation");
        await using var db = factory.NewContext();
        Assert.Equal(0, await db.Rooms.CountAsync());
    }

    [Theory]
    [InlineData("2030-01-15T13:00:00")]
    [InlineData("2030-01-15")]
    [InlineData("2030-01-15T13:00Z")]
    [InlineData("2030-02-30T13:00:00Z")]
    [InlineData("2030-01-15T13:00:00+15:00")]
    [InlineData("2030-01-15T13:00:00.12345678Z")]
    [InlineData("not-a-date")]
    public async Task BookingAndQueryTimestamps_RequireExplicitValidTimezoneAndSupportedPrecision(string timestamp)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var bodyResponse = await client.PostAsJsonAsync("/api/bookings", new { roomId, start = timestamp, end = "2030-01-15T14:00:00Z" });
        await BookingApiFactory.AssertProblemAsync(bodyResponse, HttpStatusCode.BadRequest, "Validation");
        foreach (string suffix in new[] { "availability", "bookings" })
        {
            using var queryResponse = await client.GetAsync($"/api/rooms/{roomId}/{suffix}?start={Uri.EscapeDataString(timestamp)}&end=2030-01-15T14:00:00Z");
            await BookingApiFactory.AssertProblemAsync(queryResponse, HttpStatusCode.BadRequest, "Validation");
        }

        await using var db = factory.NewContext();
        Assert.Equal(0, await db.Bookings.CountAsync());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"roomId":"bad-id","start":"2030-01-15T13:00:00Z","end":"2030-01-15T14:00:00Z"}""")]
    [InlineData("""{"roomId":"00000000-0000-0000-0000-000000000000","start":"2030-01-15T13:00:00Z","end":"2030-01-15T14:00:00Z"}""")]
    [InlineData("""{"roomId":"11111111-1111-1111-1111-111111111111","start":null,"end":"2030-01-15T14:00:00Z"}""")]
    public async Task InvalidBookingBodies_Return400BeforeRoomLookup(string body)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/bookings", content);
        await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation");
    }

    [Theory]
    [InlineData(-1, 60)]
    [InlineData(60, 60)]
    [InlineData(60, 59)]
    [InlineData(60, 89)]
    [InlineData(60, 301)]
    public async Task PastStartAndInvalidDuration_ReturnDomainValidationProblems(int start, int end)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var response = await BookingApiFactory.BookAsync(client, roomId, start, end);
        await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation");
        await using var db = factory.NewContext();
        Assert.Equal(0, await db.Bookings.CountAsync());
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task InvalidRouteIdentifiers_ReturnValidationProblems(string id)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        using var history = await client.GetAsync($"/api/rooms/{id}/bookings");
        using var availability = await client.GetAsync($"/api/rooms/{id}/availability?{BookingApiFactory.Range(0, 60)}");
        using var cancel = await client.PostAsync($"/api/bookings/{id}/cancel", null);
        await BookingApiFactory.AssertProblemAsync(history, HttpStatusCode.BadRequest, "Validation");
        await BookingApiFactory.AssertProblemAsync(availability, HttpStatusCode.BadRequest, "Validation");
        await BookingApiFactory.AssertProblemAsync(cancel, HttpStatusCode.BadRequest, "Validation");
    }

    [Theory]
    [InlineData("")]
    [InlineData("?start=2030-01-15T13:00:00Z")]
    [InlineData("?end=2030-01-15T14:00:00Z")]
    [InlineData("?start=&end=")]
    [InlineData("?start=2030-01-15T14:00:00Z&end=2030-01-15T13:00:00Z")]
    public async Task Availability_RejectsMissingPartialOrInvalidRanges(string query)
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        Guid roomId = await BookingApiFactory.CreateRoomAsync(client);
        using var response = await client.GetAsync($"/api/rooms/{roomId}/availability{query}");
        await BookingApiFactory.AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation");
        if (query.Length > 0)
        {
            using var history = await client.GetAsync($"/api/rooms/{roomId}/bookings{query}");
            await BookingApiFactory.AssertProblemAsync(history, HttpStatusCode.BadRequest, "Validation");
        }
    }

    [Fact]
    public async Task UnsupportedMediaTypeAndUnknownRoute_HaveConsistentProblemDetails()
    {
        await using var factory = await BookingApiFactory.CreateAsync();
        using var client = factory.NewClient();
        using var content = new StringContent("not JSON", Encoding.UTF8, "text/plain");
        using var mediaType = await client.PostAsync("/api/rooms", content);
        using var missing = await client.GetAsync("/unknown");
        await BookingApiFactory.AssertProblemAsync(mediaType, HttpStatusCode.UnsupportedMediaType, "Validation");
        await BookingApiFactory.AssertProblemAsync(missing, HttpStatusCode.NotFound, "HttpError");
    }
}
