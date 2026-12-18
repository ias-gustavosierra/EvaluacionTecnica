import { Component, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService } from './core/api.service';
import { SesionService } from './core/sesion.service';
import { PedidoPage } from './pedido/pedido-page';

@Component({
  selector: 'app-root',
  imports: [FormsModule, PedidoPage],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected sesion = inject(SesionService);
  private api = inject(ApiService);
  protected codigo = '';
  protected error = signal<string | null>(null);

  /** Ingreso de prueba: el enunciado no incluye proveedor de autenticación real. */
  protected ingresar(): void {
    this.error.set(null);
    const codigo = this.codigo.trim().toUpperCase();
    this.api.iniciarSesion(codigo).subscribe({
      next: (r) => this.sesion.iniciar(r.token, codigo),
      error: () => this.error.set('No fue posible iniciar la sesión de prueba.'),
    });
  }

  // Solo actividad real del usuario reinicia el reloj de inactividad.
  @HostListener('document:keydown') @HostListener('document:pointerdown') protected actividad(): void { this.sesion.actividad(); }
}
