using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Booking.IntegrationTests.Http;

public sealed class HostAndOpenApiTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task StartupDoesNotCreateOrMigrateDatabaseAndTechnicalErrorsAreSanitized(string environment)
    {
        await using var factory = await BookingApiFactory.CreateAsync(migrate: false, environment);
        using var client = factory.NewClient();
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync());
        Assert.False(File.Exists(factory.DatabasePath));

        using var failure = await client.GetAsync("/api/rooms");
        await BookingApiFactory.AssertProblemAsync(failure, HttpStatusCode.InternalServerError, "UnexpectedError");
        string body = await failure.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SQLite", body);
        Assert.DoesNotContain("Rooms", body);
        Assert.DoesNotContain(factory.DatabasePath, body);
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
        await using var db = factory.NewContext();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table'";
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task OpenApi_DescribesAllOperationsBodiesResponsesAndRequiredAvailabilityParameters()
    {
        await using var factory = await BookingApiFactory.CreateAsync(environment: "Development");
        using var client = factory.NewClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        var root = document.RootElement;
        var paths = root.GetProperty("paths");
        (string Path, string Method, string Name, string Success)[] operations =
        [
            ("/api/rooms", "post", "CreateRoom", "201"),
            ("/api/rooms", "get", "GetRooms", "200"),
            ("/api/bookings", "post", "CreateBooking", "201"),
            ("/api/bookings/{id}/cancel", "post", "CancelBooking", "204"),
            ("/api/rooms/{id}/bookings", "get", "GetBookingsByRoom", "200"),
            ("/api/rooms/{id}/availability", "get", "CheckRoomAvailability", "200")
        ];
        foreach (var expected in operations)
        {
            var operation = paths.GetProperty(expected.Path).GetProperty(expected.Method);
            Assert.Equal(expected.Name, operation.GetProperty("operationId").GetString());
            Assert.False(string.IsNullOrEmpty(operation.GetProperty("summary").GetString()));
            Assert.NotEmpty(operation.GetProperty("tags").EnumerateArray());
            var responses = operation.GetProperty("responses");
            Assert.True(responses.TryGetProperty(expected.Success, out _));
            var failure = responses.GetProperty("500").GetProperty("content").GetProperty("application/problem+json");
            Assert.True(failure.TryGetProperty("schema", out _));
            if (expected.Success == "201")
            {
                Assert.True(operation.GetProperty("requestBody").GetProperty("required").GetBoolean());
                Assert.True(operation.GetProperty("requestBody").GetProperty("content").TryGetProperty("application/json", out _));
            }
        }

        var availability = paths.GetProperty("/api/rooms/{id}/availability").GetProperty("get");
        foreach (string name in new[] { "start", "end" })
        {
            var parameter = availability.GetProperty("parameters").EnumerateArray().Single(item => item.GetProperty("name").GetString() == name);
            Assert.True(parameter.GetProperty("required").GetBoolean());
            Assert.Equal("date-time", parameter.GetProperty("schema").GetProperty("format").GetString());
        }

        Assert.True(paths.GetProperty("/api/bookings").GetProperty("post").GetProperty("responses").TryGetProperty("503", out _));
        var schemas = root.GetProperty("components").GetProperty("schemas");
        Assert.True(schemas.GetProperty("ProblemDetails").GetProperty("properties").TryGetProperty("code", out _));
        Assert.True(schemas.GetProperty("ProblemDetails").GetProperty("properties").TryGetProperty("traceId", out _));
        var status = schemas.GetProperty("BookingStatus");
        Assert.Equal(new[] { "Confirmed", "Cancelled" }, status.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        using var swagger = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
    }
}
