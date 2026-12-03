using System.Text.Json.Serialization;

namespace Infrastructure.Rest.Client.Zoom.Models;

public class ZoomUpdateMeetingRequest
{
    [JsonPropertyName("topic")]
    public string Topic { get; set; } = string.Empty;

    [JsonPropertyName("agenda")]
    public string Agenda { get; set; } = string.Empty;

    [JsonPropertyName("start_time")]
    public DateTimeOffset StartTimeUtc { get; set; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("duration")]
    public int DurationInMinutes { get; set; } = 60;

    [JsonPropertyName("timezone")]
    public string Timezone { get; set; } = "Europe/Madrid";
}
