//Modificar para nuestro proyecto
import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { PagedResultDto } from '@abp/ng.core';
import { DestinoTuristicoService } from '../../proxy/destinos-turisticos/destino-turistico.service';
import { CityDto, CitySearchRequestDto } from '../../proxy/destinos/models';
import { finalize } from 'rxjs/operators';
import { NgbPaginationModule } from '@ng-bootstrap/ng-bootstrap';
import { environment } from 'src/environments/environment';
import { RouterModule, Router } from '@angular/router';
import { DomSanitizer, SafeUrl } from '@angular/platform-browser';
import { DESTINATION_PLACEHOLDER_IMAGE } from '../destination-placeholder';

@Component({
  selector: 'app-destinations-list',
  standalone: true,
  imports: [CommonModule, FormsModule, NgbPaginationModule, RouterModule],
  templateUrl: './destinos-list.html',
  styleUrls: ['./destinos-list.scss'],
})
export class DestinationsListComponent implements OnInit {
  // Inyección de dependencias usando la nueva sintaxis de inject()
  private readonly destinationService = inject(DestinoTuristicoService);
  private readonly router = inject(Router);
  private readonly sanitizer = inject(DomSanitizer);

  /**
   * Lista de destinos obtenidos de la API
   */
  destinations: CityDto[] = [];

  /**
   * Indica si hay una petición en curso
   */
  loading = false;

  /**
   * Parámetros de búsqueda y paginación
   * - query: Término de búsqueda libre
   * - country: Filtro por país específico
   * - skipCount: Número de registros a saltar (para paginación)
   * - maxResultCount: Número máximo de registros por página
   */
  searchParams: CitySearchRequestDto = {
    skipCount: 0,
    maxResultCount: 10,
    partialName: '',
    country: '',
  };

  /**
   * Total de registros disponibles (para paginación)
   */
  totalCount = 0;

  /**
   * Página actual (basada en 1)
   */
  currentPage = 1;

  /**
   * Imagen por defecto cuando el destino no tiene imageUrl
   */
  readonly defaultImage = DESTINATION_PLACEHOLDER_IMAGE;
  private readonly safeDefaultImage: SafeUrl = this.sanitizer.bypassSecurityTrustUrl(
    DESTINATION_PLACEHOLDER_IMAGE
  );

  /**
   * Destinos populares locales
   */
  populares: any[] = []; // O usar DestinoTuristicoDto si está disponible en models.ts
  loadingPopulares = false;

  ngOnInit(): void {
    // Cargar los destinos al inicializar el componente
    //this.loadDestinations();
    this.loadPopulares();
  }

  private loadPopulares(): void {
    this.loadingPopulares = true;
    this.destinationService.getDestinosPopulares(4)
      .pipe(finalize(() => this.loadingPopulares = false))
      .subscribe({
        next: (res) => {
          this.populares = res;
        },
        error: (err) => {
          console.error('Error loading populares', err);
        }
      });
  }

  /**
   * Carga los destinos desde la API
   */
  private loadDestinations(): void {
  // 1. 🛡️ GUARDIA: Si no hay texto en el campo de búsqueda, no llamamos a la API.
  // (Asegurate de cambiar 'partialName' por el nombre exacto que tenga tu DTO)
  if (!this.searchParams.partialName || this.searchParams.partialName.trim() === '') {
    this.destinations = [];
    this.totalCount = 0;
    this.loading = false;
    return; // Cortamos la ejecución acá
  }

  this.loading = true;

  this.destinationService
    .searchCities(this.searchParams)
    .pipe(
      finalize(() => {
        this.loading = false;
      })
    )
    .subscribe({
      next: (result: PagedResultDto<CityDto>) => {
        // Asignar los resultados al array de destinos
        this.destinations = result.items || [];
        this.totalCount = result.totalCount || 0;
      },
      error: (error) => {
        // Manejar errores de la API
        console.error('Error al cargar destinos:', error);
        this.destinations = [];
        this.totalCount = 0;
      },
    });
}

  /**
   * Maneja el evento de búsqueda
   * Reinicia la paginación y recarga los datos
   */
  onSearch(): void {
    // Reiniciar a la primera página
    this.searchParams.skipCount = 0;
    this.currentPage = 1;

    // Recargar los datos
    this.loadDestinations();
  }

  /**
   * Limpia los filtros de búsqueda y recarga todos los destinos
   */
  clearSearch(): void {
    this.searchParams.partialName = '';
    this.searchParams.country = '';
    this.searchParams.region = '';
    this.searchParams.minimumPopulation = undefined;
    this.onSearch();
  }

  /**
   * Maneja errores de carga de imágenes
   * Asigna la imagen por defecto cuando falla la carga
   *
   * @param event - Evento del error de imagen
   */
  onImageError(event: Event): void {
    const img = event.target as HTMLImageElement | null;
    if (!img) {
      return;
    }

    if (img.dataset['fallbackApplied'] === 'true' || img.src === this.defaultImage) {
      return;
    }

    img.dataset['fallbackApplied'] = 'true';
    img.onerror = null;
    img.src = this.defaultImage;
  }

  /**
   * Formatea las coordenadas para mostrar
   *
   * @param latitude - Latitud del destino
   * @param longitude - Longitud del destino
   * @returns String con formato "lat, lng"
   */
  formatCoordinates(latitude: number, longitude: number): string {
    return `${latitude.toFixed(4)}, ${longitude.toFixed(4)}`;
  }

  /**
   * Formatea el número de población con separadores de miles
   *
   * @param population - Número de habitantes
   * @returns String formateado o mensaje si no hay datos
   */
  formatPopulation(population?: number): string {
    if (!population) {
      return 'N/A';
    }
    return population.toLocaleString('es-ES');
  }

  /**
   * Abre el destino en Google Maps usando las coordenadas
   *
   * @param destination - Destino turístico
   */
  openInMaps(destination: CityDto): void {
    const url = `https://www.google.com/maps/search/?api=1&query=${destination.latitude},${destination.longitude}`;
    window.open(url, '_blank');
  }

  /**
   * Navega al detalle del destino
   */
  goToDetail(id: number): void {
    // Necesitamos inyectar el router arriba, pero podemos usar window.location o el router.
    // Como ya importamos inject(), vamos a injectar Router.
    this.router.navigate(['/destinos', id]);
  }

  /**
   * Maneja el cambio de página
   *
   * @param page - Número de la nueva página (basada en 1)
   */
  onPageChange(page: number): void {
    this.currentPage = page;
    // Calcular el skipCount basado en la página actual
    this.searchParams.skipCount = (page - 1) * this.searchParams.maxResultCount;
    this.loadDestinations();
  }

  /**
   * Devuelve la URL de la imagen de un destino.
   * @param imageUrl - URL relativa o absoluta de la imagen
   */
  getDestinationImage(imageUrl?: string | null): string | SafeUrl {
    const trimmed = imageUrl?.trim();
    if (!trimmed) {
      return this.safeDefaultImage;
    }
    if (/^(https?:\/\/|data:)/i.test(trimmed)) {
      return trimmed;
    }
    return environment.apis.default.url + trimmed;
  }
}
