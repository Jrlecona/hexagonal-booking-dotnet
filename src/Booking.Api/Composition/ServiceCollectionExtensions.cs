using System.Diagnostics;
using System.Text.Json.Serialization;
using Booking.Api.Common;
using Booking.Application.Bookings.CancelBooking;
using Booking.Application.Bookings.CreateBooking;
using Booking.Application.Bookings.GetBookingsByRoom;
using Booking.Application.Rooms.CheckRoomAvailability;
using Booking.Application.Rooms.CreateRoom;
using Booking.Application.Rooms.GetRooms;
using Booking.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace Booking.Api.Composition;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddBookingApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddBookingInfrastructure(configuration.GetConnectionString("Booking")
            ?? throw new InvalidOperationException("ConnectionStrings:Booking must be configured."));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<CreateRoomHandler>();
        services.AddScoped<GetRoomsHandler>();
        services.AddScoped<CreateBookingHandler>();
        services.AddScoped<CancelBookingHandler>();
        services.AddScoped<GetBookingsByRoomHandler>();
        services.AddScoped<CheckRoomAvailabilityHandler>();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.RespectNullableAnnotations = true;
            options.SerializerOptions.RespectRequiredConstructorParameters = true;
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
            options.SerializerOptions.Converters.Add(new ExplicitOffsetDateTimeOffsetConverter());
        });
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddSingleton<IProblemDetailsWriter, JsonProblemDetailsWriter>();
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
            context.ProblemDetails.Extensions.TryAdd("code", context.ProblemDetails.Status switch
            {
                400 or 415 => "Validation",
                >= 500 => "UnexpectedError",
                _ => "HttpError"
            });
            context.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
        });
        services.AddHealthChecks();
        services.AddOpenApi(options =>
        {
            options.AddOperationTransformer((operation, context, token) =>
            {
                if (operation.Parameters is not null)
                {
                    foreach (var parameter in operation.Parameters.OfType<OpenApiParameter>().Where(parameter => parameter.Name is "start" or "end"))
                    {
                        parameter.Required = operation.OperationId == "CheckRoomAvailability";
                        parameter.Description = "ISO 8601 timestamp with seconds, optional 1–7 fractional digits, and explicit Z or +/-HH:mm offset. Supply both boundaries together.";
                        parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "date-time" };
                    }
                }

                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, context, token) =>
            {
                if (context.JsonTypeInfo.Type == typeof(ProblemDetails))
                {
                    schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
                    schema.Properties["code"] = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        Description = "Application error code: Validation, RoomNotFound, BookingNotFound, RoomInactive, BookingConflict, or StorageContention. Routing errors use HttpError; unexpected failures use UnexpectedError."
                    };
                    schema.Properties["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "Request trace identifier for server-side diagnostics." };
                }

                return Task.CompletedTask;
            });
        });
        return services;
    }
}
