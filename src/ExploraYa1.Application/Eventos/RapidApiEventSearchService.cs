using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExploraYa1.Eventos;

public class RapidApiEventSearchService : IEventSearchService
{
    private const string DefaultBaseUrl = "https://real-time-events-search.p.rapidapi.com/";
    private const string RapidApiKeyHeader = "X-RapidAPI-Key";
    private const string RapidApiHostHeader = "X-RapidAPI-Host";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly RapidApiEventsOptions _options;
    private readonly ILogger<RapidApiEventSearchService> _logger;

    public RapidApiEventSearchService(
        HttpClient httpClient,
        IOptions<RapidApiEventsOptions> options,
        ILogger<RapidApiEventSearchService> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<EventoExternoDto>> GetEventsByCityAsync(
        string city,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(city))
        {
            return Array.Empty<EventoExternoDto>();
        }

        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogWarning(
                "RapidAPI event search skipped because integration is disabled or API key is not configured.");
            return Array.Empty<EventoExternoDto>();
        }

        var trimmedCity = city.Trim();
        var configuredBaseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? DefaultBaseUrl
            : _options.BaseUrl.Trim();
        var normalizedBaseUrl = configuredBaseUrl.EndsWith("/", StringComparison.Ordinal)
            ? configuredBaseUrl
            : configuredBaseUrl + "/";

        if (!Uri.TryCreate(normalizedBaseUrl, UriKind.Absolute, out var baseUri))
        {
            _logger.LogWarning(
                "RapidAPI event search skipped because BaseUrl '{BaseUrl}' is not a valid absolute URI.",
                configuredBaseUrl);
            return Array.Empty<EventoExternoDto>();
        }

        var query = $"events in {trimmedCity}";
        var relativePath =
            $"search-events?query={Uri.EscapeDataString(query)}&is_virtual={(_options.IsVirtual ? "true" : "false")}";
        if (!string.IsNullOrWhiteSpace(_options.Date))
        {
            relativePath += $"&date={Uri.EscapeDataString(_options.Date.Trim())}";
        }

        var apiHost = string.IsNullOrWhiteSpace(_options.ApiHost)
            ? baseUri.Host
            : _options.ApiHost.Trim();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, relativePath));
            request.Headers.Add(RapidApiKeyHeader, _options.ApiKey);
            request.Headers.Add(RapidApiHostHeader, apiHost);

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "RapidAPI events endpoint returned status code {StatusCode} while searching events for city '{City}'.",
                    (int)response.StatusCode,
                    trimmedCity);
                return Array.Empty<EventoExternoDto>();
            }

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<RapidApiEventsResponse>(
                contentStream,
                SerializerOptions,
                cancellationToken);

            var events = payload?.Data;
            if (events is null || events.Count == 0)
            {
                return Array.Empty<EventoExternoDto>();
            }

            var limit = _options.Limit > 0 ? _options.Limit : 10;
            var results = new List<EventoExternoDto>(Math.Min(events.Count, limit));
            foreach (var item in events)
            {
                if (results.Count >= limit)
                {
                    break;
                }

                if (item is null || string.IsNullOrWhiteSpace(item.Name))
                {
                    continue;
                }

                results.Add(new EventoExternoDto
                {
                    ExternalEventId = item.EventId ?? string.Empty,
                    Name = item.Name,
                    City = !string.IsNullOrWhiteSpace(item.Venue?.City) ? item.Venue.City : trimmedCity,
                    VenueName = item.Venue?.Name,
                    StartDate = ParseStartDate(item.StartTimeUtc, item.StartTime),
                    Url = item.Link
                });
            }

            return results;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(
                ex,
                "RapidAPI events request timed out while searching events for city '{City}'.",
                trimmedCity);
            return Array.Empty<EventoExternoDto>();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "HTTP error occurred while querying RapidAPI events endpoint for city '{City}'.",
                trimmedCity);
            return Array.Empty<EventoExternoDto>();
        }
        catch (JsonException ex)
        {
            _logger.LogError(
                ex,
                "Failed to deserialize RapidAPI events response for city '{City}'.",
                trimmedCity);
            return Array.Empty<EventoExternoDto>();
        }
    }

    private static DateTime? ParseStartDate(string? startTimeUtc, string? startTime)
    {
        if (!string.IsNullOrWhiteSpace(startTimeUtc) &&
            DateTimeOffset.TryParse(
                startTimeUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var utcDateTimeOffset))
        {
            return utcDateTimeOffset.UtcDateTime;
        }

        if (!string.IsNullOrWhiteSpace(startTime) &&
            DateTime.TryParse(
                startTime,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var fallbackDateTime))
        {
            return fallbackDateTime;
        }

        return null;
    }

    private sealed class RapidApiEventsResponse
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("data")]
        public List<RapidApiEventItem>? Data { get; set; }
    }

    private sealed class RapidApiEventItem
    {
        [JsonPropertyName("event_id")]
        public string? EventId { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("link")]
        public string? Link { get; set; }

        [JsonPropertyName("start_time_utc")]
        public string? StartTimeUtc { get; set; }

        [JsonPropertyName("start_time")]
        public string? StartTime { get; set; }

        [JsonPropertyName("venue")]
        public RapidApiEventVenue? Venue { get; set; }
    }

    private sealed class RapidApiEventVenue
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("full_address")]
        public string? FullAddress { get; set; }
    }
}
