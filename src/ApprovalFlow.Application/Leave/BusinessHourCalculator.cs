namespace ApprovalFlow.Application.Leave;

public sealed class BusinessHourCalculator
{
    private static readonly TimeOnly[] SegmentStarts = [new(9, 0), new(13, 0)];
    private static readonly TimeOnly[] SegmentEnds = [new(12, 0), new(18, 0)];
    private readonly TimeZoneInfo _timeZone;

    public BusinessHourCalculator()
    {
        _timeZone = FindTaipeiTimeZone();
    }

    public decimal Calculate(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            return 0;
        }

        var localStart = TimeZoneInfo.ConvertTime(start, _timeZone);
        var localEnd = TimeZoneInfo.ConvertTime(end, _timeZone);
        var totalHours = 0m;

        for (var date = DateOnly.FromDateTime(localStart.DateTime);
             date <= DateOnly.FromDateTime(localEnd.DateTime);
             date = date.AddDays(1))
        {
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            for (var index = 0; index < SegmentStarts.Length; index++)
            {
                var segmentStart = AtLocalTime(date, SegmentStarts[index]);
                var segmentEnd = AtLocalTime(date, SegmentEnds[index]);
                var overlapStart = localStart > segmentStart ? localStart : segmentStart;
                var overlapEnd = localEnd < segmentEnd ? localEnd : segmentEnd;

                if (overlapEnd > overlapStart)
                {
                    totalHours += (decimal)(overlapEnd - overlapStart).TotalHours;
                }
            }
        }

        return decimal.Round(totalHours, 2, MidpointRounding.AwayFromZero);
    }

    private DateTimeOffset AtLocalTime(DateOnly date, TimeOnly time)
    {
        var localDateTime = date.ToDateTime(time, DateTimeKind.Unspecified);
        return new DateTimeOffset(localDateTime, _timeZone.GetUtcOffset(localDateTime));
    }

    private static TimeZoneInfo FindTaipeiTimeZone()
    {
        foreach (var id in new[] { "Asia/Taipei", "Taipei Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }

        throw new TimeZoneNotFoundException("Taipei time zone is not available.");
    }
}
