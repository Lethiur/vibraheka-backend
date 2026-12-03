using NMoneys;
using Riok.Mapperly.Abstractions;
using VibraHeka.Application.Events.Commands.AdminCreateEvent;
using VibraHeka.Application.Events.Commands.AdminUpdateEvent;
using VibraHeka.Application.Events.Queries.GetEvents;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Web.Events;

namespace VibraHeka.Web.Controllers.Events;

[Mapper]
public partial class EventMapper
{
    [MapProperty(nameof(CreateEventRequest.StartDate), nameof(AdminCreateEventCommand.EventDate))]
    [MapProperty(nameof(CreateEventRequest.Name), nameof(AdminCreateEventCommand.EventName))]
    [MapProperty(nameof(CreateEventRequest.Description), nameof(AdminCreateEventCommand.EventDescription))]
    [MapProperty(nameof(CreateEventRequest.Timezone), nameof(AdminCreateEventCommand.EventTimezone))]
    [MapProperty(nameof(CreateEventRequest.Price), nameof(AdminCreateEventCommand.Price))]
    [MapProperty(nameof(CreateEventRequest.Duration), nameof(AdminCreateEventCommand.Duration), Use = nameof(MapDuration))]
    [MapProperty(nameof(CreateEventRequest.CurrencyCode), nameof(AdminCreateEventCommand.CurrencyCode), Use = nameof(MapCurrencyCode))]
    public partial AdminCreateEventCommand ToCommand(CreateEventRequest request);

    public AdminUpdateEventCommand ToUpdateCommand(string eventId, UpdateEventRequest request) =>
        MapToUpdateCommand(request, eventId);

    [MapProperty(nameof(UpdateEventRequest.Name), nameof(AdminUpdateEventCommand.EventName))]
    [MapProperty(nameof(UpdateEventRequest.Description), nameof(AdminUpdateEventCommand.EventDescription))]
    [MapProperty(nameof(UpdateEventRequest.StartDate), nameof(AdminUpdateEventCommand.EventDate))]
    [MapProperty(nameof(UpdateEventRequest.Timezone), nameof(AdminUpdateEventCommand.EventTimezone))]
    private partial AdminUpdateEventCommand MapToUpdateCommand(UpdateEventRequest request, string eventId);

    private static int MapDuration(double duration) => (int)duration;

    private static CurrencyIsoCode MapCurrencyCode(string currencyCode) =>
        Enum.TryParse<CurrencyIsoCode>(currencyCode, ignoreCase: true, out CurrencyIsoCode parsed)
            ? parsed
            : default;
    
    [MapProperty(nameof(GetEventsRequest.From), nameof(GetEventsQuery.StartDate))]
    [MapProperty(nameof(GetEventsRequest.To), nameof(GetEventsQuery.EndDate))]
    public partial GetEventsQuery ToQuery(GetEventsRequest request);
    
    [MapProperty(nameof(EventEntity.ID), nameof(EventDTO.Id))]
    [MapProperty(nameof(EventEntity.EventPassword), nameof(EventDTO.Password))]
    [MapProperty(nameof(EventEntity.EventTimezone), nameof(EventDTO.Timezone))]
    [MapProperty(nameof(EventEntity.EventLink), nameof(EventDTO.Link))]
    [MapProperty(nameof(EventEntity.Created), nameof(EventDTO.CreatedAt))]
    [MapProperty(nameof(EventEntity.LastModified), nameof(EventDTO.LastUpdatedAt))]
    [MapProperty(nameof(EventEntity.EventDateUtc), nameof(EventDTO.StartDate))]
    [MapperIgnoreSource(nameof(EventEntity.CreatedBy))]
    [MapperIgnoreSource(nameof(EventEntity.LastModifiedBy))]
    [MapperIgnoreSource(nameof(EventEntity.EventID))]
    [MapperIgnoreSource(nameof(EventEntity.ExternalMeetingId))]
    public partial EventDTO ToResponse(EventEntity entity);
    
    [MapProperty(nameof(id), nameof(CreateEventResponse.Id))]
    public partial CreateEventResponse ToResponse(string id);
}
