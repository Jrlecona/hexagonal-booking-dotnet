using Booking.Api.Bookings;
using Booking.Api.Composition;
using Booking.Api.Rooms;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBookingApi(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "HexagonalBooking v1");
    });
}

app.MapHealthChecks("/health");
app.MapRoomEndpoints();
app.MapBookingEndpoints();

app.Run();

// Expose the entry point to WebApplicationFactory integration tests.
public partial class Program;
