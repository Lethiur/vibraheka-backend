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
    public const string FailedToDeleteEventMeeting = "EV-011";
    public const string FailedToRegisterEventAttendee = "EV-012";
    public const string FailedToUnregisterEventAttendee = "EV-013";
    public const string FailedToSaveEvent = "EV-014";
    public const string FailedToQueryEvents = "EV-015";
    public const string FailedToUpdateEvent = "EV-016";
    public const string FailedToDeleteEvent = "EV-017";
}
