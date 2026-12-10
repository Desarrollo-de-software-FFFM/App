using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Xunit;

namespace ExploraYa1.Eventos;

public class RapidApiEventSearchServiceTests
{
    [Fact]
    public async Task GetEventsByCityAsync_ValidResponse_ReturnsMappedEventsAndSendsRapidApiHeaders()
    {
        const string rapidApiJson = """
        {
          "status": "OK",
          "data": [
            {
              "event_id": "RAPID-EVT-001",
              "name": "Coldplay World Tour",
              "link": "https://events.example.com/madrid/coldplay",
              "start_time_utc": "2026-07-15 20:30:00",
              "start_time": "2026-07-15 22:30:00",
              "venue": {
                "name": "Estadio Santiago Bernabeu",
                "city": "Madrid",
                "full_address": "Av. de Concha Espina 1, Madrid, Spain"
              }
            },
            {
              "event_id": "RAPID-EVT-002",
              "name": "Madrid Jazz Festival",
              "link": "https://events.example.com/madrid/jazz",
              "start_time": "2026-08-20 19:00:00",
              "venue": {
                "name": "Teatro Real",
                "city": "",
                "full_address": "Plaza de Isabel II, Madrid, Spain"
              }
            },
            {
              "event_id": "RAPID-EVT-003",
              "name": "Third Event Beyond Limit",
              "link": "https://events.example.com/madrid/third",
              "start_time_utc": "2026-09-01 18:00:00",
              "venue": {
                "name": "WiZink Center",
                "city": "Madrid",
                "full_address": "Av. Felipe II, Madrid, Spain"
              }
            }
          ]
        }
        """;

        using var handler = FakeHttpMessageHandler.FromJson(rapidApiJson);
        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new RapidApiEventsOptions
        {
            BaseUrl = "https://real-time-events-search.p.rapidapi.com/",
            ApiHost = "real-time-events-search.p.rapidapi.com",
            ApiKey = "test-rapidapi-key-123",
            Date = "any",
            IsVirtual = false,
            Limit = 2,
            Enabled = true
        });
        var logger = Substitute.For<ILogger<RapidApiEventSearchService>>();
        var service = new RapidApiEventSearchService(httpClient, options, logger);

        var result = await service.GetEventsByCityAsync("Madrid");

        handler.Requests.Count.ShouldBe(1);
        var capturedRequest = handler.Requests[0];
        capturedRequest.RequestUri.ShouldNotBeNull();
        capturedRequest.RequestUri!.AbsolutePath.ShouldBe("/search-events");
        capturedRequest.RequestUri.Query.ShouldContain("query=events%20in%20Madrid");
        capturedRequest.RequestUri.Query.ShouldContain("is_virtual=false");
        capturedRequest.RequestUri.Query.ShouldContain("date=any");

        var query = HttpUtility.ParseQueryString(capturedRequest.RequestUri.Query);
        query["query"].ShouldBe("events in Madrid");
        query["is_virtual"].ShouldBe("false");
        query["date"].ShouldBe("any");

        capturedRequest.GetHeader("X-RapidAPI-Key").ShouldBe("test-rapidapi-key-123");
        capturedRequest.GetHeader("X-RapidAPI-Host").ShouldBe("real-time-events-search.p.rapidapi.com");

        result.Count.ShouldBe(2);

        var firstEvent = result[0];
        firstEvent.ExternalEventId.ShouldBe("RAPID-EVT-001");
        firstEvent.Name.ShouldBe("Coldplay World Tour");
        firstEvent.City.ShouldBe("Madrid");
        firstEvent.VenueName.ShouldBe("Estadio Santiago Bernabeu");
        firstEvent.StartDate.ShouldBe(new DateTime(2026, 7, 15, 20, 30, 0, DateTimeKind.Utc));
        firstEvent.Url.ShouldBe("https://events.example.com/madrid/coldplay");

        var secondEvent = result[1];
        secondEvent.ExternalEventId.ShouldBe("RAPID-EVT-002");
        secondEvent.Name.ShouldBe("Madrid Jazz Festival");
        secondEvent.City.ShouldBe("Madrid");
        secondEvent.VenueName.ShouldBe("Teatro Real");
        secondEvent.StartDate.ShouldBe(new DateTime(2026, 8, 20, 19, 0, 0, DateTimeKind.Utc));
        secondEvent.Url.ShouldBe("https://events.example.com/madrid/jazz");
    }

    [Theory]
    [InlineData("""{"status":"OK","data":[]}""")]
    [InlineData("""{"status":"OK"}""")]
    public async Task GetEventsByCityAsync_EmptyOrNullData_ReturnsEmptyList(string responseJson)
    {
        using var handler = FakeHttpMessageHandler.FromJson(responseJson);
        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new RapidApiEventsOptions
        {
            ApiKey = "test-rapidapi-key",
            Enabled = true
        });
        var logger = Substitute.For<ILogger<RapidApiEventSearchService>>();
        var service = new RapidApiEventSearchService(httpClient, options, logger);

        var result = await service.GetEventsByCityAsync("Cordoba");

        handler.Requests.Count.ShouldBe(1);
        result.ShouldNotBeNull();
        result.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetEventsByCityAsync_HttpErrorStatusCode_ReturnsEmptyList(HttpStatusCode statusCode)
    {
        using var handler = FakeHttpMessageHandler.FromJson("""{"message":"error"}""", statusCode);
        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new RapidApiEventsOptions
        {
            ApiKey = "test-rapidapi-key",
            Enabled = true
        });
        var logger = Substitute.For<ILogger<RapidApiEventSearchService>>();
        var service = new RapidApiEventSearchService(httpClient, options, logger);

        var result = await service.GetEventsByCityAsync("Buenos Aires");

        handler.Requests.Count.ShouldBe(1);
        result.ShouldNotBeNull();
        result.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    [InlineData(false, "valid-api-key")]
    public async Task GetEventsByCityAsync_MissingApiKeyOrDisabled_DoesNotCallApiAndReturnsEmptyList(
        bool enabled,
        string apiKey)
    {
        using var handler = FakeHttpMessageHandler.FromJson("""{"status":"OK","data":[]}""");
        using var httpClient = new HttpClient(handler);
        var options = Options.Create(new RapidApiEventsOptions
        {
            ApiKey = apiKey,
            Enabled = enabled
        });
        var logger = Substitute.For<ILogger<RapidApiEventSearchService>>();
        var service = new RapidApiEventSearchService(httpClient, options, logger);

        var result = await service.GetEventsByCityAsync("Madrid");

        handler.Requests.ShouldBeEmpty();
        result.ShouldNotBeNull();
        result.ShouldBeEmpty();
    }
}

internal sealed record CapturedHttpRequest(
    Uri? RequestUri,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Headers)
{
    public string? GetHeader(string name)
    {
        return Headers.TryGetValue(name, out var values) ? values.FirstOrDefault() : null;
    }
}

internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;
    private readonly List<Uri> _requestedUris = new();
    private readonly List<CapturedHttpRequest> _requests = new();

    public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder ?? throw new ArgumentNullException(nameof(responder));
    }

    public IReadOnlyList<Uri> RequestedUris => _requestedUris;
    public IReadOnlyList<CapturedHttpRequest> Requests => _requests;

    public static FakeHttpMessageHandler FromJson(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        return new FakeHttpMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.RequestUri is not null)
        {
            _requestedUris.Add(request.RequestUri);
        }

        var capturedHeaders = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
        {
            capturedHeaders[header.Key] = header.Value.ToList();
        }

        _requests.Add(new CapturedHttpRequest(request.RequestUri, capturedHeaders));

        return _responder(request, cancellationToken);
    }
}
