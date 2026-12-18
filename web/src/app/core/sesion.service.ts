import { Injectable, NgZone, computed, inject, signal } from '@angular/core';
import { SESION } from './config';

/**
 * Sesión en MEMORIA: el token y todo dato personal viven solo en señales de este servicio.
 * Nunca se escribe en localStorage, sessionStorage, IndexedDB ni cookies (política de seguridad de la información).
 * Inactividad = sin teclado/puntero del usuario durante 5 min. El servidor aplica la misma vigencia al token.
 */
@Injectable({ providedIn: 'root' })
export class SesionService {
  private zone = inject(NgZone);
  private _token = signal<string | null>(null);
  private _codigo = signal<string | null>(null);
  readonly aviso = signal(false);
  readonly expirada = signal(false);
  readonly activa = computed(() => this._token() !== null);
  readonly codigo = this._codigo.asReadonly();
  /** Se invoca al expirar, para que quien guarde datos personales los borre. */
  onExpira: () => void = () => {};
  /** El servicio de API lo asigna para renovar el token con una petición autenticada. */
  renovarEnServidor: () => void = () => {};

  private tAviso?: ReturnType<typeof setTimeout>;
  private tExpira?: ReturnType<typeof setTimeout>;
  private ultimaRenovacion = 0;

  get token(): string | null { return this._token(); }

  iniciar(token: string, codigo: string): void {
    this._token.set(token); this._codigo.set(codigo);
    this.expirada.set(false); this.aviso.set(false);
    this.ultimaRenovacion = Date.now();
    this.armar();
  }

  /** El servidor devuelve un token renovado (cabecera X-Token) en cada respuesta autenticada. */
  actualizarToken(token: string): void { if (this._token()) { this._token.set(token); this.ultimaRenovacion = Date.now(); } }

  /** Actividad real del usuario: reinicia el reloj de inactividad y, como máximo 1 vez por minuto, renueva el token. */
  actividad(): void {
    if (!this.activa()) return;
    this.aviso.set(false);
    this.armar();
    if (Date.now() - this.ultimaRenovacion >= SESION.renovarCadaMs) { this.ultimaRenovacion = Date.now(); this.renovarEnServidor(); }
  }

  /** Acción explícita "Seguir en sesión". */
  extender(): void { this.ultimaRenovacion = Date.now(); this.aviso.set(false); this.armar(); this.renovarEnServidor(); }

  cerrar(porInactividad = false): void {
    clearTimeout(this.tAviso); clearTimeout(this.tExpira);
    this._token.set(null); this._codigo.set(null); this.aviso.set(false);
    this.expirada.set(porInactividad);
    this.onExpira();
  }

  private armar(): void {
    clearTimeout(this.tAviso); clearTimeout(this.tExpira);
    this.zone.runOutsideAngular(() => {
      this.tAviso = setTimeout(() => this.zone.run(() => this.aviso.set(true)), SESION.avisoMs);
      this.tExpira = setTimeout(() => this.zone.run(() => this.cerrar(true)), SESION.inactividadMs);
    });
  }
}
