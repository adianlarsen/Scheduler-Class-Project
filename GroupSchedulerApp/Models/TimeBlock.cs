
namespace GroupSchedulerApp.Models;

// A span of time (used for busy blocks and free blocks).
public class TimeBlock
{
    public string? Title { get; set; }
    public Guid BlockId { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}