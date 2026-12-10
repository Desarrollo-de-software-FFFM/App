namespace ExploraYa1.Eventos;

public sealed record EventSyncResult(
    int DestinationsQueried,
    int EventsFound,
    int NotificationsCreated);
