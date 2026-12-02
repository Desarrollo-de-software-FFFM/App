import { Component, inject } from '@angular/core';
import { AuthService } from '@abp/ng.core';
import { RouterModule } from '@angular/router';
import { DestinationsListComponent } from '../destinos/destinos-list/destinos-list';

@Component({
  selector: 'app-home',
  templateUrl: './home.component.html',
  styleUrls: ['./home.component.scss'],
  standalone: true,
  imports: [DestinationsListComponent, RouterModule],
})
export class HomeComponent {
  private authService = inject(AuthService);

  get hasLoggedIn(): boolean {
    return this.authService.isAuthenticated;
  }
}
