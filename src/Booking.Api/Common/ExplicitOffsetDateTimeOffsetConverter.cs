using System.Text.Json;
using System.Text.Json.Serialization;

namespace Booking.Api.Common;

public sealed class ExplicitOffsetDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !TimestampInput.TryParse(reader.GetString(), out DateTimeOffset value))
        {
            throw new JsonException("Timestamp must include seconds and an explicit Z or +/-HH:mm timezone offset.");
        }

        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToUniversalTime());
}
