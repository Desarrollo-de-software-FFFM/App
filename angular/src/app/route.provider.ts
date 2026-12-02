import { RoutesService, eLayoutType } from '@abp/ng.core';
import { inject, provideAppInitializer } from '@angular/core';

export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
  }),
];

function configureRoutes() {
  const routes = inject(RoutesService);
  routes.add([
      {
        path: '/',
        name: 'Inicio',
        iconClass: 'fas fa-home',
        order: 1,
        layout: eLayoutType.application,
      },
      {
        path: '/favoritos',
        name: 'Favoritos',
        iconClass: 'fas fa-heart',
        order: 2,
        layout: eLayoutType.application,
        requiredPolicy: 'ExploraYa1',
      },
      {
        path: '/destinos',
        name: 'Destinos',
        iconClass: 'fas fa-map-marked-alt',
        order: 3,
        layout: eLayoutType.application,
      },
      {
        path: '/viajeros',
        name: 'Viajeros',
        iconClass: 'fas fa-users',
        order: 4,
        layout: eLayoutType.application,
      },
  ]);
}
