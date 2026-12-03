namespace VibraHeka.Domain.Events.Errors;

public static class EventErrors
{
    public static readonly string EventNotFound = "EV-001";
    public static readonly string FailedToCreateEventMeeting = "EV-002";
    public static readonly string FailedToCreateSellableItem = "EV-003";
    public static readonly string InvalidEventId = "EV-004";
    public static readonly string FailedToUpdateEventMeeting = "EV-005";
    public static readonly string InvalidEventName = "EV-006";
    public static readonly string InvalidEventDescription = "EV-007";
    public static readonly string InvalidEventDuration = "EV-008";
    public static readonly string InvalidEventTimezone = "EV-009";
    public static readonly string InvalidEventDate = "EV-010";
}
