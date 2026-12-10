namespace ExploraYa1.Eventos;

public class EventSyncWorkerOptions
{
    public const string SectionName = "EventSyncWorker";

    public int PeriodMs { get; set; } = 3_600_000;
}
