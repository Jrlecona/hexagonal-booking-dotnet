using Booking.Domain.ValueObjects;

namespace Booking.UnitTests.Domain;

public sealed class TimeRangeTests
{
    private static readonly DateTimeOffset Start = new(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-TimeSpan.TicksPerHour)]
    public void Create_RejectsEndAtOrBeforeStart(long differenceInTicks)
    {
        var exception = Assert.Throws<ArgumentException>(() => TimeRange.Create(Start, Start.AddTicks(differenceInTicks)));

        Assert.Equal("end", exception.ParamName);
    }

    [Fact]
    public void Create_NormalizesDifferentOffsetsAndMeasuresElapsedDuration()
    {
        DateTimeOffset start = Start.ToOffset(TimeSpan.FromHours(5.5));
        DateTimeOffset end = Start.AddHours(1).ToOffset(TimeSpan.FromHours(-4));

        var range = TimeRange.Create(start, end);

        Assert.Equal(Start, range.Start);
        Assert.Equal(Start.AddHours(1), range.End);
        Assert.Equal(TimeSpan.Zero, range.Start.Offset);
        Assert.Equal(TimeSpan.Zero, range.End.Offset);
        Assert.Equal(TimeSpan.FromHours(1), range.Duration);
    }

    [Fact]
    public void Create_RejectsSameInstantExpressedWithDifferentOffsets()
    {
        Assert.Throws<ArgumentException>(() =>
            TimeRange.Create(Start.ToOffset(TimeSpan.FromHours(-4)), Start.ToOffset(TimeSpan.FromHours(8))));
    }

    [Fact]
    public void Create_OrdersInstantsRatherThanLocalClockTimes()
    {
        DateTimeOffset start = Start.ToOffset(TimeSpan.FromHours(8));
        DateTimeOffset end = Start.AddHours(1).ToOffset(TimeSpan.FromHours(-4));

        Assert.True(end.DateTime < start.DateTime);
        Assert.Equal(TimeSpan.FromHours(1), TimeRange.Create(start, end).Duration);
        Assert.Throws<ArgumentException>(() => TimeRange.Create(end, start));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5 * TimeSpan.TicksPerHour)]
    public void Create_DoesNotImposeBookingSpecificDurationLimits(long durationInTicks)
    {
        var range = TimeRange.Create(Start, Start.AddTicks(durationInTicks));

        Assert.Equal(TimeSpan.FromTicks(durationInTicks), range.Duration);
    }

    [Fact]
    public void Equality_UsesBothUtcBoundariesWithConsistentHashCodes()
    {
        var first = TimeRange.Create(Start, Start.AddHours(1));
        var equivalent = TimeRange.Create(
            Start.ToOffset(TimeSpan.FromHours(5.5)),
            Start.AddHours(1).ToOffset(TimeSpan.FromHours(-4)));
        var differentStart = TimeRange.Create(Start.AddTicks(1), first.End);
        var differentEnd = TimeRange.Create(first.Start, first.End.AddTicks(1));

        Assert.NotSame(first, equivalent);
        Assert.Equal(first, equivalent);
        Assert.True(first == equivalent);
        Assert.Equal(first.GetHashCode(), equivalent.GetHashCode());
        Assert.Single(new HashSet<TimeRange> { first, equivalent });
        Assert.NotEqual(first, differentStart);
        Assert.NotEqual(first, differentEnd);
        Assert.True(first != differentStart);
        Assert.False(first.Equals(null));
    }

    [Theory]
    [InlineData(-120, -60, false)]
    [InlineData(-60, 0, false)]
    [InlineData(60, 120, false)]
    [InlineData(120, 180, false)]
    [InlineData(0, 60, true)]
    [InlineData(-30, 30, true)]
    [InlineData(30, 90, true)]
    [InlineData(15, 45, true)]
    [InlineData(-30, 90, true)]
    [InlineData(0, 30, true)]
    [InlineData(30, 60, true)]
    public void Overlaps_UsesSymmetricHalfOpenIntervals(int startMinutes, int endMinutes, bool expected)
    {
        var range = TimeRange.Create(Start, Start.AddHours(1));
        var other = TimeRange.Create(
            Start.AddMinutes(startMinutes).ToOffset(TimeSpan.FromHours(3)),
            Start.AddMinutes(endMinutes).ToOffset(TimeSpan.FromHours(-2)));

        Assert.Equal(expected, range.Overlaps(other));
        Assert.Equal(expected, other.Overlaps(range));
    }

    [Fact]
    public void Overlaps_DetectsSingleTickIntersectionButAllowsExactAdjacency()
    {
        var range = TimeRange.Create(Start, Start.AddHours(1));
        var precedingIntersection = TimeRange.Create(Start.AddMinutes(-30), Start.AddTicks(1));
        var followingIntersection = TimeRange.Create(range.End.AddTicks(-1), range.End.AddMinutes(30));
        var adjacent = TimeRange.Create(range.End, range.End.AddTicks(1));

        Assert.True(range.Overlaps(precedingIntersection));
        Assert.True(range.Overlaps(followingIntersection));
        Assert.False(range.Overlaps(adjacent));
    }

    [Fact]
    public void Overlaps_RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => TimeRange.Create(Start, Start.AddHours(1)).Overlaps(null!));
    }
}
