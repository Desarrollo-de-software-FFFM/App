using System;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Account;
using Volo.Abp.Identity;
using Volo.Abp.AutoMapper;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Modularity;
using System.Net.Http;
using ExploraYa1.Destinos;
using ExploraYa1.DestinosTuristicos;
using ExploraYa1.Eventos;
using ExploraYa1.Monitoreo;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Domain.Repositories;

namespace ExploraYa1;

[DependsOn(
    typeof(ExploraYa1DomainModule),
    typeof(ExploraYa1ApplicationContractsModule),
    typeof(AbpBackgroundWorkersModule),
    typeof(AbpPermissionManagementApplicationModule),
    typeof(AbpFeatureManagementApplicationModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpAccountApplicationModule),
    typeof(AbpSettingManagementApplicationModule)
    )]
public class ExploraYa1ApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();

        Configure<AbpAutoMapperOptions>(options =>
        {
            options.AddMaps<ExploraYa1ApplicationModule>();
        });

        Configure<RapidApiEventsOptions>(configuration.GetSection(RapidApiEventsOptions.SectionName));
        Configure<EventSyncWorkerOptions>(configuration.GetSection(EventSyncWorkerOptions.SectionName));

        // Registra el servicio HttpClient para GeoDbCitySearchService
        context.Services.AddHttpClient<GeoDbCitySearchService>();
        context.Services.AddTransient<ICitySearchService>(sp =>
            new ApiExternaLogDecorator(
                sp.GetRequiredService<GeoDbCitySearchService>(),
                sp.GetRequiredService<IRepository<ApiExternaLog, Guid>>(),
                sp.GetRequiredService<ILogger<ApiExternaLogDecorator>>()
            ));
        context.Services.AddTransient<ICrearActualizarCalificacion, CrearCalificacionService>();
        context.Services.AddTransient<IEventoNotificacionProcessor, EventoNotificacionProcessor>();

        context.Services.AddHttpClient<IEventSearchService, RapidApiEventSearchService>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<RapidApiEventsOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                var baseUrl = options.BaseUrl.EndsWith("/", StringComparison.Ordinal)
                    ? options.BaseUrl
                    : options.BaseUrl + "/";
                client.BaseAddress = new Uri(baseUrl);
            }
            client.Timeout = TimeSpan.FromSeconds(15);
        });
    }
}
