import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, retry, throwError, timeout, timer } from 'rxjs';
import { API_URL } from './config';
import { Asesora, CAMPANA_ACTUAL, PedidoCreado, SolicitudPedido } from './modelos';
import { SesionService } from './sesion.service';

/** Tiempo de espera y reintentos del cliente actual (4.1): 10 s y 2 reintentos. Ahora son seguros: misma Idempotency-Key. */
export const ESPERA_MS = 10_000;
export const REINTENTOS = 2;

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);
  private url = inject(API_URL);
  private sesion = inject(SesionService);

  constructor() { this.sesion.renovarEnServidor = () => { const c = this.sesion.codigo(); if (c) this.asesora(c).subscribe({ error: () => {} }); }; }

  /** Ingreso de prueba (solo desarrollo): obtiene el token de la asesora indicada. */
  iniciarSesion(codigo: string): Observable<{ token: string }> {
    return this.http.post<{ token: string }>(`${this.url}/dev/token/${encodeURIComponent(codigo)}`, {});
  }

  asesora(codigo: string): Observable<Asesora> {
    return this.http.get<Asesora>(`${this.url}/asesoras/${encodeURIComponent(codigo)}`);
  }

  /** Mismo cuerpo y misma clave en todos los reintentos: el servidor responde con el pedido ya registrado, no crea otro. */
  registrarPedido(cuerpo: SolicitudPedido, claveIdempotencia: string): Observable<PedidoCreado> {
    const headers = new HttpHeaders({ 'Idempotency-Key': claveIdempotencia });
    return this.http.post<PedidoCreado>(`${this.url}/campanas/${CAMPANA_ACTUAL}/pedidos`, cuerpo, { headers })
      .pipe(timeout(ESPERA_MS), retry({ count: REINTENTOS, delay: (e) => (e?.status ? throwError(() => e) : timer(0)) }));
  }
}
