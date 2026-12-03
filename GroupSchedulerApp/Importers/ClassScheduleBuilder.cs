using System.Globalization;
using GroupSchedulerApp.Models;

namespace GroupSchedulerApp.Importers;

// One class's weekly meeting pattern, such as Monday and Wednesday, 10:00 to 10:50.
public record ClassMeeting(string Name, List<DayOfWeek> Days, TimeOnly Start, TimeOnly End);

// Turns weekly class meetings into dated busy blocks for a semester.
public static class ClassScheduleBuilder
{
    // Accepts full names or abbreviations of at least three letters: "Monday", "mon", "Wed".
    public static bool TryParseDay(string? text, out DayOfWeek day)
    {
        day = default;
        var cleaned = text?.Trim() ?? "";

        if (cleaned.Length < 3)
            return false;

        foreach (var candidate in Enum.GetValues<DayOfWeek>())
        {
            if (candidate.ToString().StartsWith(cleaned, StringComparison.OrdinalIgnoreCase))
            {
                day = candidate;
                return true;
            }
        }

        return false;
    }

    // Accepts 24-hour times such as "9:30" or "14:15".
    public static bool TryParseTime(string? text, out TimeOnly time) =>
        TimeOnly.TryParseExact(
            text?.Trim(), "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    // Creates one busy block for every day in the range (both ends included)
    // on which a class meets.
    public static List<TimeBlock> BuildBusyBlocks(
        DateTime semesterStart, DateTime semesterEnd, IEnumerable<ClassMeeting> classes)
    {
        var meetings = classes.ToList();
        var blocks = new List<TimeBlock>();

        for (var date = semesterStart.Date; date <= semesterEnd.Date; date = date.AddDays(1))
        {
            foreach (var meeting in meetings)
            {
                if (!meeting.Days.Contains(date.DayOfWeek))
                    continue;

                blocks.Add(new TimeBlock
                {
                    Start = date + meeting.Start.ToTimeSpan(),
                    End = date + meeting.End.ToTimeSpan()
                });
            }
        }

        return blocks.OrderBy(b => b.Start).ToList();
    }
}