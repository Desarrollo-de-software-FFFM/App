using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace ExploraYa1.Eventos;

public class EventosDestinosBackgroundWorker : AsyncPeriodicBackgroundWorkerBase
{
    private const int DefaultPeriodMs = 3_600_000;

    public EventosDestinosBackgroundWorker(
        AbpAsyncTimer timer,
        IServiceScopeFactory serviceScopeFactory,
        IOptions<EventSyncWorkerOptions> options)
        : base(timer, serviceScopeFactory)
    {
        ArgumentNullException.ThrowIfNull(options);
        Timer.Period = options.Value.PeriodMs > 0 ? options.Value.PeriodMs : DefaultPeriodMs;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        Logger.LogInformation("Starting destination events synchronization cycle.");

        var processor = workerContext.ServiceProvider.GetRequiredService<IEventoNotificacionProcessor>();
        var uowManager = workerContext.ServiceProvider.GetService<IUnitOfWorkManager>();

        EventSyncResult result;
        if (uowManager is not null)
        {
            using var uow = uowManager.Begin(requiresNew: true);
            result = await processor.ProcessAsync(workerContext.CancellationToken);
            await uow.CompleteAsync(workerContext.CancellationToken);
        }
        else
        {
            result = await processor.ProcessAsync(workerContext.CancellationToken);
        }

        Logger.LogInformation(
            "Completed destination events synchronization cycle. DestinationsQueried={DestinationsQueried}, EventsFound={EventsFound}, NotificationsCreated={NotificationsCreated}.",
            result.DestinationsQueried,
            result.EventsFound,
            result.NotificationsCreated);
    }
}
