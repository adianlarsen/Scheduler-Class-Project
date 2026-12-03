namespace GroupSchedulerApp.Models;

// Represents an event displayed on the calendar.
// Combines information from several existing models.
public class CalendarEvent
{
    public Guid? BlockId { get; set; }
    public int Id { get; set; }

    public string Title { get; set; } = "";

    public string EventType { get; set; } = "";

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    public int? GroupId { get; set; }

    public string GroupName { get; set; } = "";

    public int? TaskId { get; set; }

    public string Description { get; set; } = "";

    public List<string> Participants { get; set; } = new();
}