import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { ApiService, ESPERA_MS, REINTENTOS } from './api.service';

describe('ApiService.registrarPedido', () => {
  let api: ApiService; let http: HttpTestingController;
  const cuerpo = { lineas: [{ codigo: '20533', cantidad: 1 }], direccionEntrega: 'Cra 50 # 45-12', celularContacto: '3004182296' };
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ApiService); http = TestBed.inject(HttpTestingController);
  });

  it('tras un timeout reintenta con la MISMA Idempotency-Key (no duplica pedidos)', fakeAsync(() => {
    let ok: unknown;
    api.registrarPedido(cuerpo, 'clave-fija').subscribe((r) => (ok = r));
    for (let i = 0; i <= REINTENTOS - 1; i++) { // sin respuesta: vence el timeout de 10 s y se reintenta
      expect(http.match(() => true).length).toBe(1);
      tick(ESPERA_MS);
      tick(0);
    }
    const ultima = http.expectOne(() => true);
    expect(ultima.request.headers.get('Idempotency-Key')).toBe('clave-fija');
    ultima.flush({ id: 'P-1' });
    expect(ok).toEqual({ id: 'P-1' } as any);
  }));

  it('una respuesta definitiva del servidor (409/422) no se reintenta', () => {
    let status = 0;
    api.registrarPedido(cuerpo, 'k').subscribe({ error: (e) => (status = e.status) });
    http.expectOne(() => true).flush({ codigo: 'CUPO_INSUFICIENTE' }, { status: 409, statusText: 'Conflict' });
    http.expectNone(() => true);
    expect(status).toBe(409);
  });
});
