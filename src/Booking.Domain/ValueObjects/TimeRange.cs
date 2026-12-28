namespace Booking.Domain.ValueObjects;

public sealed record TimeRange
{
    private TimeRange(DateTimeOffset start, DateTimeOffset end)
    {
        Start = start;
        End = end;
    }

    public DateTimeOffset Start { get; }
    public DateTimeOffset End { get; }
    public TimeSpan Duration => End - Start;

    public static TimeRange Create(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            throw new ArgumentException("End time must be after start time.", nameof(end));
        }

        return new TimeRange(start.ToUniversalTime(), end.ToUniversalTime());
    }

    public bool Overlaps(TimeRange other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Start < other.End && other.Start < End;
    }
}
