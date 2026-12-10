using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;
using Volo.Abp.Uow;
using Xunit;

namespace ExploraYa1.Eventos;

public class EventosDestinosBackgroundWorkerTests
{
    [Fact]
    public void Constructor_ConfiguresAbpAsyncTimerPeriodFromOptions()
    {
        var timer = new AbpAsyncTimer();
        var serviceScopeFactory = Substitute.For<IServiceScopeFactory>();
        var options = Options.Create(new EventSyncWorkerOptions { PeriodMs = 60_000 });

        var worker = new TestableEventosDestinosBackgroundWorker(timer, serviceScopeFactory, options);

        worker.ConfiguredPeriodMs.ShouldBe(60_000);
        timer.Period.ShouldBe(60_000);
    }

    [Fact]
    public void Constructor_InvalidOrZeroPeriod_FallsBackToDefaultPeriod()
    {
        var timer = new AbpAsyncTimer();
        var serviceScopeFactory = Substitute.For<IServiceScopeFactory>();
        var options = Options.Create(new EventSyncWorkerOptions { PeriodMs = 0 });

        var worker = new TestableEventosDestinosBackgroundWorker(timer, serviceScopeFactory, options);

        worker.ConfiguredPeriodMs.ShouldBe(3_600_000);
        timer.Period.ShouldBe(3_600_000);
    }

    [Fact]
    public async Task DoWorkAsync_ResolvesProcessorAndExecutesInsideUnitOfWork()
    {
        var timer = new AbpAsyncTimer();
        var serviceScopeFactory = Substitute.For<IServiceScopeFactory>();
        var options = Options.Create(new EventSyncWorkerOptions { PeriodMs = 60_000 });
        var worker = new TestableEventosDestinosBackgroundWorker(timer, serviceScopeFactory, options);

        var lazyServiceProvider = Substitute.For<IAbpLazyServiceProvider>();
        lazyServiceProvider
            .LazyGetService<ILogger>(Arg.Any<Func<IServiceProvider, object>>())
            .Returns(NullLogger.Instance);
        worker.LazyServiceProvider = lazyServiceProvider;

        var processor = Substitute.For<IEventoNotificacionProcessor>();
        processor
            .ProcessAsync(Arg.Any<CancellationToken>())
            .Returns(new EventSyncResult(DestinationsQueried: 2, EventsFound: 4, NotificationsCreated: 3));

        var uow = Substitute.For<IUnitOfWork>();
        var uowManager = Substitute.For<IUnitOfWorkManager>();
        uowManager
            .Begin(Arg.Any<AbpUnitOfWorkOptions>(), requiresNew: true)
            .Returns(uow);

        var serviceProvider = Substitute.For<IServiceProvider>();
        serviceProvider
            .GetService(typeof(IEventoNotificacionProcessor))
            .Returns(processor);
        serviceProvider
            .GetService(typeof(IUnitOfWorkManager))
            .Returns(uowManager);

        using var cts = new CancellationTokenSource();
        var context = new PeriodicBackgroundWorkerContext(serviceProvider, cts.Token);

        await worker.RunDoWorkAsync(context);

        uowManager.Received(1).Begin(Arg.Any<AbpUnitOfWorkOptions>(), requiresNew: true);
        await processor.Received(1).ProcessAsync(cts.Token);
        await uow.Received(1).CompleteAsync(cts.Token);
        uow.Received(1).Dispose();
    }

    private sealed class TestableEventosDestinosBackgroundWorker : EventosDestinosBackgroundWorker
    {
        public TestableEventosDestinosBackgroundWorker(
            AbpAsyncTimer timer,
            IServiceScopeFactory serviceScopeFactory,
            IOptions<EventSyncWorkerOptions> options)
            : base(timer, serviceScopeFactory, options)
        {
        }

        public int ConfiguredPeriodMs => Timer.Period;

        public Task RunDoWorkAsync(PeriodicBackgroundWorkerContext context)
        {
            return DoWorkAsync(context);
        }
    }
}
