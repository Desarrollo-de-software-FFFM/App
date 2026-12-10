using System.Threading;
using System.Threading.Tasks;

namespace ExploraYa1.Eventos;

public interface IEventoNotificacionProcessor
{
    Task<EventSyncResult> ProcessAsync(CancellationToken cancellationToken = default);
}
