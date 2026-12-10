using System;

namespace ExploraYa1.Eventos;

public class EventoExternoDto
{
    public string ExternalEventId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? VenueName { get; set; }
    public DateTime? StartDate { get; set; }
    public string? Url { get; set; }
}
