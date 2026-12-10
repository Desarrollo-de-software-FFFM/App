using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using ExploraYa1.Destinos;
using ExploraYa1.Notificaciones;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace ExploraYa1.Eventos;

public class EventoNotificacionProcessorTests
{
    [Fact]
    public async Task ProcessAsync_MultipleUsersSameDestination_QueriesApiOnceAndNotifiesSubscribedUsersOnly()
    {
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var user3 = Guid.NewGuid();
        var madridId = Guid.NewGuid();
        var buenosAiresId = Guid.NewGuid();

        var favoritos = new List<Favorito>
        {
            new(madridId, user1),
            new(madridId, user2),
            new(buenosAiresId, user3)
        };
        var destinos = new List<DestinoTuristico>
        {
            CreateDestino(madridId, "Madrid"),
            CreateDestino(buenosAiresId, "Buenos Aires")
        };

        var madridEvent = new EventoExternoDto
        {
            ExternalEventId = "ev-mad-1",
            Name = "Rock in Madrid",
            City = "Madrid",
            VenueName = "WiZink Center",
            StartDate = new DateTime(2026, 9, 10, 21, 0, 0, DateTimeKind.Utc),
            Url = "https://www.ticketmaster.com/event/ev-mad-1"
        };
        var buenosAiresEvent = new EventoExternoDto
        {
            ExternalEventId = "ev-ba-1",
            Name = "Tango Gala Night",
            City = "Buenos Aires",
            VenueName = "Teatro Colon",
            StartDate = new DateTime(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc),
            Url = "https://www.ticketmaster.com/event/ev-ba-1"
        };

        var eventSearchService = Substitute.For<IEventSearchService>();
        eventSearchService
            .GetEventsByCityAsync("Madrid", Arg.Any<CancellationToken>())
            .Returns(new[] { madridEvent });
        eventSearchService
            .GetEventsByCityAsync("Buenos Aires", Arg.Any<CancellationToken>())
            .Returns(new[] { buenosAiresEvent });

        var (processor, _, _, notificacionRepo, inserted) = CreateProcessor(
            favoritos,
            destinos,
            existingNotifications: new List<Notificacion>(),
            eventSearchService);

        var result = await processor.ProcessAsync();

        result.DestinationsQueried.ShouldBe(2);
        result.EventsFound.ShouldBe(2);
        result.NotificationsCreated.ShouldBe(3);

        await eventSearchService.Received(1).GetEventsByCityAsync("Madrid", Arg.Any<CancellationToken>());
        await eventSearchService.Received(1).GetEventsByCityAsync("Buenos Aires", Arg.Any<CancellationToken>());
        await notificacionRepo.Received(1).InsertManyAsync(
            Arg.Any<IEnumerable<Notificacion>>(),
            autoSave: true,
            cancellationToken: Arg.Any<CancellationToken>());

        inserted.Count.ShouldBe(3);
        inserted.ShouldAllBe(n => n.Leida == false);

        var madridNotifications = inserted.Where(n => n.DestinoId == madridId).ToList();
        madridNotifications.Count.ShouldBe(2);
        madridNotifications.Select(n => n.UserId).ShouldBe(new[] { user1, user2 }, ignoreOrder: true);
        madridNotifications.ShouldNotContain(n => n.UserId == user3);

        var expectedMadridTitle = EventoNotificacionProcessor.BuildNotificationTitle("Madrid", madridEvent.Name);
        foreach (var notification in madridNotifications)
        {
            notification.Titulo.ShouldBe(expectedMadridTitle);
            notification.Mensaje.ShouldContain("WiZink Center");
            notification.Mensaje.ShouldContain("10/09/2026 21:00 UTC");
            notification.Mensaje.ShouldContain("https://www.ticketmaster.com/event/ev-mad-1");
        }

        var baNotifications = inserted.Where(n => n.DestinoId == buenosAiresId).ToList();
        baNotifications.Count.ShouldBe(1);
        baNotifications[0].UserId.ShouldBe(user3);
        baNotifications[0].Titulo.ShouldBe(
            EventoNotificacionProcessor.BuildNotificationTitle("Buenos Aires", buenosAiresEvent.Name));
        baNotifications[0].Mensaje.ShouldContain("Teatro Colon");
        baNotifications[0].Mensaje.ShouldContain("05/10/2026");
        baNotifications[0].Mensaje.ShouldContain("https://www.ticketmaster.com/event/ev-ba-1");
    }

    [Fact]
    public async Task ProcessAsync_ExistingNotificationWithSameTitle_DoesNotCreateDuplicates()
    {
        var userWithExisting = Guid.NewGuid();
        var userWithoutExisting = Guid.NewGuid();
        var madridId = Guid.NewGuid();

        var favoritos = new List<Favorito>
        {
            new(madridId, userWithExisting),
            new(madridId, userWithoutExisting)
        };
        var destinos = new List<DestinoTuristico>
        {
            CreateDestino(madridId, "Madrid")
        };

        var externalEvent = new EventoExternoDto
        {
            ExternalEventId = "ev-1",
            Name = "Symphony Night",
            City = "Madrid",
            VenueName = "Auditorio Nacional",
            StartDate = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc),
            Url = "https://www.ticketmaster.com/event/ev-1"
        };

        var existingTitle = EventoNotificacionProcessor.BuildNotificationTitle("Madrid", externalEvent.Name);
        var existingNotifications = new List<Notificacion>
        {
            new(Guid.NewGuid())
            {
                UserId = userWithExisting,
                DestinoId = madridId,
                Titulo = existingTitle.ToLowerInvariant(),
                Mensaje = "Previously generated notification",
                Leida = false
            }
        };

        var eventSearchService = Substitute.For<IEventSearchService>();
        eventSearchService
            .GetEventsByCityAsync("Madrid", Arg.Any<CancellationToken>())
            .Returns(new[] { externalEvent });

        var (processor, _, _, notificacionRepo, inserted) = CreateProcessor(
            favoritos,
            destinos,
            existingNotifications,
            eventSearchService);

        var firstResult = await processor.ProcessAsync();

        firstResult.DestinationsQueried.ShouldBe(1);
        firstResult.EventsFound.ShouldBe(1);
        firstResult.NotificationsCreated.ShouldBe(1);

        inserted.Count.ShouldBe(1);
        inserted[0].UserId.ShouldBe(userWithoutExisting);
        inserted[0].DestinoId.ShouldBe(madridId);
        inserted[0].Titulo.ShouldBe(existingTitle);

        // Simulate the newly inserted notification now existing in persistence and run a second cycle.
        existingNotifications.AddRange(inserted);
        var secondResult = await processor.ProcessAsync();

        secondResult.DestinationsQueried.ShouldBe(1);
        secondResult.EventsFound.ShouldBe(1);
        secondResult.NotificationsCreated.ShouldBe(0);

        await notificacionRepo.Received(1).InsertManyAsync(
            Arg.Any<IEnumerable<Notificacion>>(),
            autoSave: true,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_DuplicateEventInSameResponse_CreatesOnlyOneNotificationPerUser()
    {
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var destinoId = Guid.NewGuid();

        var favoritos = new List<Favorito>
        {
            new(destinoId, user1),
            new(destinoId, user2)
        };
        var destinos = new List<DestinoTuristico>
        {
            CreateDestino(destinoId, "Barcelona")
        };

        var duplicateEvents = new[]
        {
            new EventoExternoDto
            {
                ExternalEventId = "ev-dup-1",
                Name = "Primavera Sound",
                City = "Barcelona",
                VenueName = "Parc del Forum"
            },
            new EventoExternoDto
            {
                ExternalEventId = "ev-dup-2",
                Name = "  primavera sound  ",
                City = "Barcelona",
                VenueName = "Parc del Forum"
            }
        };

        var eventSearchService = Substitute.For<IEventSearchService>();
        eventSearchService
            .GetEventsByCityAsync("Barcelona", Arg.Any<CancellationToken>())
            .Returns(duplicateEvents);

        var (processor, _, _, notificacionRepo, inserted) = CreateProcessor(
            favoritos,
            destinos,
            existingNotifications: new List<Notificacion>(),
            eventSearchService);

        var result = await processor.ProcessAsync();

        result.DestinationsQueried.ShouldBe(1);
        result.EventsFound.ShouldBe(2);
        result.NotificationsCreated.ShouldBe(2);

        inserted.Count.ShouldBe(2);
        inserted.Select(n => n.UserId).ShouldBe(new[] { user1, user2 }, ignoreOrder: true);
        await notificacionRepo.Received(1).InsertManyAsync(
            Arg.Any<IEnumerable<Notificacion>>(),
            autoSave: true,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_NoFavoritos_DoesNotQueryApiOrInsertNotifications()
    {
        var eventSearchService = Substitute.For<IEventSearchService>();
        var (processor, _, destinoRepo, notificacionRepo, inserted) = CreateProcessor(
            favoritos: new List<Favorito>(),
            destinos: new List<DestinoTuristico>(),
            existingNotifications: new List<Notificacion>(),
            eventSearchService);

        var result = await processor.ProcessAsync();

        result.ShouldBe(new EventSyncResult(0, 0, 0));
        inserted.ShouldBeEmpty();

        await eventSearchService.DidNotReceiveWithAnyArgs()
            .GetEventsByCityAsync(default!, default);
        await destinoRepo.DidNotReceiveWithAnyArgs()
            .GetListAsync(default(Expression<Func<DestinoTuristico, bool>>)!, default, default);
        await notificacionRepo.DidNotReceiveWithAnyArgs()
            .InsertManyAsync(default!, default, default);
    }

    [Fact]
    public async Task ProcessAsync_OneDestinationFails_ContinuesProcessingRemainingDestinations()
    {
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var failingDestinoId = Guid.NewGuid();
        var healthyDestinoId = Guid.NewGuid();

        var favoritos = new List<Favorito>
        {
            new(failingDestinoId, user1),
            new(healthyDestinoId, user2)
        };
        var destinos = new List<DestinoTuristico>
        {
            CreateDestino(failingDestinoId, "Madrid"),
            CreateDestino(healthyDestinoId, "Lisbon")
        };

        var lisbonEvent = new EventoExternoDto
        {
            ExternalEventId = "ev-lis-1",
            Name = "Fado Festival",
            City = "Lisbon",
            VenueName = "Coliseu dos Recreios",
            StartDate = new DateTime(2026, 12, 2, 20, 0, 0, DateTimeKind.Utc),
            Url = "https://www.ticketmaster.com/event/ev-lis-1"
        };

        var eventSearchService = Substitute.For<IEventSearchService>();
        eventSearchService
            .GetEventsByCityAsync("Madrid", Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Upstream connection error"));
        eventSearchService
            .GetEventsByCityAsync("Lisbon", Arg.Any<CancellationToken>())
            .Returns(new[] { lisbonEvent });

        var (processor, _, _, notificacionRepo, inserted) = CreateProcessor(
            favoritos,
            destinos,
            existingNotifications: new List<Notificacion>(),
            eventSearchService);

        var result = await processor.ProcessAsync();

        result.DestinationsQueried.ShouldBe(2);
        result.EventsFound.ShouldBe(1);
        result.NotificationsCreated.ShouldBe(1);

        inserted.Count.ShouldBe(1);
        inserted[0].UserId.ShouldBe(user2);
        inserted[0].DestinoId.ShouldBe(healthyDestinoId);
        inserted[0].Titulo.ShouldBe(
            EventoNotificacionProcessor.BuildNotificationTitle("Lisbon", lisbonEvent.Name));
        inserted[0].Leida.ShouldBeFalse();

        await notificacionRepo.Received(1).InsertManyAsync(
            Arg.Any<IEnumerable<Notificacion>>(),
            autoSave: true,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_WithSimulatedRapidApiHttpResponse_QueriesApiAndGeneratesNotifications()
    {
        const string rapidApiJson = """
        {
          "status": "OK",
          "data": [
            {
              "event_id": "RAPID-EVT-900",
              "name": "Buenos Aires Rock Fest",
              "link": "https://events.example.com/buenos-aires/rock-fest",
              "start_time_utc": "2026-11-18 22:00:00",
              "venue": {
                "name": "Movistar Arena",
                "city": "Buenos Aires",
                "full_address": "Humboldt 450, Buenos Aires, Argentina"
              }
            }
          ]
        }
        """;

        var userId = Guid.NewGuid();
        var destinoId = Guid.NewGuid();
        var favoritos = new List<Favorito> { new(destinoId, userId) };
        var destinos = new List<DestinoTuristico> { CreateDestino(destinoId, "Buenos Aires") };

        using var handler = FakeHttpMessageHandler.FromJson(rapidApiJson);
        using var httpClient = new HttpClient(handler);
        var rapidApiOptions = Options.Create(new RapidApiEventsOptions
        {
            BaseUrl = "https://real-time-events-search.p.rapidapi.com/",
            ApiHost = "real-time-events-search.p.rapidapi.com",
            ApiKey = "e2e-simulated-key",
            Date = "any",
            IsVirtual = false,
            Limit = 10,
            Enabled = true
        });
        var searchLogger = Substitute.For<ILogger<RapidApiEventSearchService>>();
        var realSearchService = new RapidApiEventSearchService(httpClient, rapidApiOptions, searchLogger);

        var (processor, _, _, notificacionRepo, inserted) = CreateProcessor(
            favoritos,
            destinos,
            existingNotifications: new List<Notificacion>(),
            realSearchService);

        var result = await processor.ProcessAsync();

        handler.Requests.Count.ShouldBe(1);
        var capturedRequest = handler.Requests[0];
        capturedRequest.RequestUri.ShouldNotBeNull();
        capturedRequest.RequestUri!.AbsolutePath.ShouldBe("/search-events");
        var query = HttpUtility.ParseQueryString(capturedRequest.RequestUri.Query);
        query["query"].ShouldBe("events in Buenos Aires");
        query["is_virtual"].ShouldBe("false");
        query["date"].ShouldBe("any");
        capturedRequest.GetHeader("X-RapidAPI-Key").ShouldBe("e2e-simulated-key");
        capturedRequest.GetHeader("X-RapidAPI-Host").ShouldBe("real-time-events-search.p.rapidapi.com");

        result.ShouldBe(new EventSyncResult(1, 1, 1));
        await notificacionRepo.Received(1).InsertManyAsync(
            Arg.Any<IEnumerable<Notificacion>>(),
            autoSave: true,
            cancellationToken: Arg.Any<CancellationToken>());

        inserted.Count.ShouldBe(1);
        var notification = inserted[0];
        notification.UserId.ShouldBe(userId);
        notification.DestinoId.ShouldBe(destinoId);
        notification.Leida.ShouldBeFalse();
        notification.Titulo.ShouldBe("Nuevo evento en Buenos Aires: Buenos Aires Rock Fest");
        notification.Mensaje.ShouldContain("Movistar Arena");
        notification.Mensaje.ShouldContain("18/11/2026 22:00 UTC");
        notification.Mensaje.ShouldContain("https://events.example.com/buenos-aires/rock-fest");
    }

    private static DestinoTuristico CreateDestino(Guid id, string nombre)
    {
        var destino = new DestinoTuristico
        {
            Nombre = nombre,
            Poblacion = 1_000_000,
            Latitud = 0f,
            Longuitud = 0f,
            ImagenUrl = "https://example.com/city.jpg",
            CalificacionGeneral = 5
        };

        EntityHelper.TrySetId(destino, () => id);
        return destino;
    }

    private static (
        EventoNotificacionProcessor Processor,
        IRepository<Favorito, Guid> FavoritoRepo,
        IRepository<DestinoTuristico, Guid> DestinoRepo,
        IRepository<Notificacion, Guid> NotificacionRepo,
        List<Notificacion> InsertedNotifications)
        CreateProcessor(
            List<Favorito> favoritos,
            List<DestinoTuristico> destinos,
            List<Notificacion> existingNotifications,
            IEventSearchService eventSearchService)
    {
        var favoritoRepo = Substitute.For<IRepository<Favorito, Guid>>();
        favoritoRepo
            .GetListAsync(false, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(favoritos));

        var destinoRepo = Substitute.For<IRepository<DestinoTuristico, Guid>>();
        destinoRepo
            .GetListAsync(
                Arg.Any<Expression<Func<DestinoTuristico, bool>>>(),
                false,
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<DestinoTuristico, bool>>>().Compile();
                return Task.FromResult(destinos.Where(predicate).ToList());
            });

        var insertedNotifications = new List<Notificacion>();
        var notificacionRepo = Substitute.For<IRepository<Notificacion, Guid>>();
        notificacionRepo
            .GetListAsync(
                Arg.Any<Expression<Func<Notificacion, bool>>>(),
                false,
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var predicate = callInfo.Arg<Expression<Func<Notificacion, bool>>>().Compile();
                return Task.FromResult(existingNotifications.Where(predicate).ToList());
            });

        notificacionRepo
            .When(repo => repo.InsertManyAsync(
                Arg.Any<IEnumerable<Notificacion>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()))
            .Do(callInfo =>
            {
                insertedNotifications.AddRange(callInfo.Arg<IEnumerable<Notificacion>>());
            });

        var logger = Substitute.For<ILogger<EventoNotificacionProcessor>>();
        var processor = new EventoNotificacionProcessor(
            favoritoRepo,
            destinoRepo,
            notificacionRepo,
            eventSearchService,
            logger);

        return (processor, favoritoRepo, destinoRepo, notificacionRepo, insertedNotifications);
    }
}
