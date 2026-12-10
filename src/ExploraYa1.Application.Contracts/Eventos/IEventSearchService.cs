using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ExploraYa1.Eventos;

public interface IEventSearchService
{
    Task<IReadOnlyList<EventoExternoDto>> GetEventsByCityAsync(
        string city,
        CancellationToken cancellationToken = default);
}
