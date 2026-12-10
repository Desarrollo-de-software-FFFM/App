using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ExploraYa1.Destinos;
using ExploraYa1.Notificaciones;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace ExploraYa1.Eventos;

public class EventoNotificacionProcessor : IEventoNotificacionProcessor, ITransientDependency
{
    public const int MaxTituloLength = 200;
    public const int MaxMensajeLength = 2000;

    private readonly IRepository<Favorito, Guid> _favoritoRepository;
    private readonly IRepository<DestinoTuristico, Guid> _destinoRepository;
    private readonly IRepository<Notificacion, Guid> _notificacionRepository;
    private readonly IEventSearchService _eventSearchService;
    private readonly ILogger<EventoNotificacionProcessor> _logger;

    public EventoNotificacionProcessor(
        IRepository<Favorito, Guid> favoritoRepository,
        IRepository<DestinoTuristico, Guid> destinoRepository,
        IRepository<Notificacion, Guid> notificacionRepository,
        IEventSearchService eventSearchService,
        ILogger<EventoNotificacionProcessor> logger)
    {
        ArgumentNullException.ThrowIfNull(favoritoRepository);
        ArgumentNullException.ThrowIfNull(destinoRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(eventSearchService);
        ArgumentNullException.ThrowIfNull(logger);

        _favoritoRepository = favoritoRepository;
        _destinoRepository = destinoRepository;
        _notificacionRepository = notificacionRepository;
        _eventSearchService = eventSearchService;
        _logger = logger;
    }

    public async Task<EventSyncResult> ProcessAsync(CancellationToken cancellationToken = default)
    {
        var favoritos = await _favoritoRepository.GetListAsync(
            includeDetails: false,
            cancellationToken: cancellationToken);

        if (favoritos is null || favoritos.Count == 0)
        {
            return new EventSyncResult(0, 0, 0);
        }

        var usersByDestino = favoritos
            .GroupBy(f => f.DestinoTuristicoId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(f => f.UserId).Distinct().ToList());

        var destinoIds = usersByDestino.Keys.ToList();

        var destinos = await _destinoRepository.GetListAsync(
            d => destinoIds.Contains(d.Id),
            includeDetails: false,
            cancellationToken: cancellationToken);

        if (destinos is null || destinos.Count == 0)
        {
            return new EventSyncResult(0, 0, 0);
        }

        var existingNotifications = await _notificacionRepository.GetListAsync(
            n => n.DestinoId.HasValue && destinoIds.Contains(n.DestinoId.Value),
            includeDetails: false,
            cancellationToken: cancellationToken);

        var deduplicationKeys = new HashSet<(Guid UserId, Guid DestinoId, string Titulo)>();
        if (existingNotifications is not null)
        {
            foreach (var notification in existingNotifications)
            {
                if (notification is null || !notification.DestinoId.HasValue)
                {
                    continue;
                }

                deduplicationKeys.Add((
                    notification.UserId,
                    notification.DestinoId.Value,
                    NormalizeTitleKey(notification.Titulo)));
            }
        }

        var destinationsQueried = 0;
        var eventsFound = 0;
        var newNotifications = new List<Notificacion>();

        foreach (var destino in destinos)
        {
            if (destino is null ||
                string.IsNullOrWhiteSpace(destino.Nombre) ||
                !usersByDestino.TryGetValue(destino.Id, out var subscribedUserIds) ||
                subscribedUserIds.Count == 0)
            {
                continue;
            }

            destinationsQueried++;

            IReadOnlyList<EventoExternoDto>? events;
            try
            {
                events = await _eventSearchService.GetEventsByCityAsync(destino.Nombre, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to retrieve external events for destination '{DestinationName}' ({DestinationId}).",
                    destino.Nombre,
                    destino.Id);
                continue;
            }

            if (events is null || events.Count == 0)
            {
                continue;
            }

            eventsFound += events.Count;

            foreach (var evento in events)
            {
                if (evento is null || string.IsNullOrWhiteSpace(evento.Name))
                {
                    continue;
                }

                var titulo = BuildNotificationTitle(destino.Nombre, evento.Name);
                var normalizedTitle = NormalizeTitleKey(titulo);
                var mensaje = BuildNotificationMessage(destino.Nombre, evento);

                foreach (var userId in subscribedUserIds)
                {
                    var key = (userId, destino.Id, normalizedTitle);
                    if (!deduplicationKeys.Add(key))
                    {
                        continue;
                    }

                    newNotifications.Add(new Notificacion(Guid.NewGuid())
                    {
                        UserId = userId,
                        DestinoId = destino.Id,
                        Titulo = titulo,
                        Mensaje = mensaje,
                        Leida = false,
                        Fecha = DateTime.UtcNow
                    });
                }
            }
        }

        if (newNotifications.Count > 0)
        {
            await _notificacionRepository.InsertManyAsync(
                newNotifications,
                autoSave: true,
                cancellationToken: cancellationToken);
        }

        return new EventSyncResult(destinationsQueried, eventsFound, newNotifications.Count);
    }

    public static string BuildNotificationTitle(string destinationName, string eventName)
    {
        var cleanDestination = (destinationName ?? string.Empty).Trim();
        var cleanEvent = (eventName ?? string.Empty).Trim();
        var rawTitle = $"Nuevo evento en {cleanDestination}: {cleanEvent}";
        return Truncate(rawTitle, MaxTituloLength);
    }

    public static string BuildNotificationMessage(string destinationName, EventoExternoDto evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var cleanDestination = (destinationName ?? string.Empty).Trim();
        var cleanEvent = (evento.Name ?? string.Empty).Trim();

        var builder = new StringBuilder();
        builder.Append($"Se ha programado un nuevo evento en {cleanDestination}: {cleanEvent}.");

        if (!string.IsNullOrWhiteSpace(evento.VenueName))
        {
            builder.Append($" Lugar: {evento.VenueName.Trim()}.");
        }

        if (evento.StartDate.HasValue)
        {
            var startDate = evento.StartDate.Value;
            var formattedDate = startDate.TimeOfDay == TimeSpan.Zero
                ? startDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : $"{startDate.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)} UTC";
            builder.Append($" Fecha: {formattedDate}.");
        }

        if (!string.IsNullOrWhiteSpace(evento.Url))
        {
            builder.Append($" Más información: {evento.Url.Trim()}");
        }

        return Truncate(builder.ToString(), MaxMensajeLength);
    }

    private static string NormalizeTitleKey(string? titulo)
    {
        return (titulo ?? string.Empty).Trim().ToUpperInvariant();
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value.Substring(0, maxLength).TrimEnd();
    }
}
