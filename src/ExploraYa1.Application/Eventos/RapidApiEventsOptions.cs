namespace ExploraYa1.Eventos;

public class RapidApiEventsOptions
{
    public const string SectionName = "RapidApiEvents";

    public string BaseUrl { get; set; } = "https://real-time-events-search.p.rapidapi.com/";
    public string ApiHost { get; set; } = "real-time-events-search.p.rapidapi.com";
    public string ApiKey { get; set; } = string.Empty;
    public string Date { get; set; } = "any";
    public bool IsVirtual { get; set; } = false;
    public int Limit { get; set; } = 10;
    public bool Enabled { get; set; } = true;
}
