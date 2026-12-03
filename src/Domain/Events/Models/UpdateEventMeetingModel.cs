namespace VibraHeka.Domain.Events.Models;

public class UpdateEventMeetingModel
{
    public long MeetingId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset StartDate { get; set; }
    public int Duration { get; set; }
    public string EventTimezone { get; set; } = string.Empty;
}
