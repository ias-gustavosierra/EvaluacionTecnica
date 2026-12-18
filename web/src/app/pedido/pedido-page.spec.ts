import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import axe from 'axe-core';
import { of, throwError } from 'rxjs';
import { ApiService } from '../core/api.service';
import { Asesora } from '../core/modelos';
import { SesionService } from '../core/sesion.service';
import { PedidoPage } from './pedido-page';

const asesora: Asesora = { codigo: 'A-118230', nombre: 'Luz Marina Restrepo Gil', documento: '**.***.877', celular: '3004182296',
  direccionEntrega: 'Cra 50 # 45-12, Bello', estado: 'Activa', cupoDisponible: 450000, pedidoCampanaActual: null };

const WCAG = { runOnly: { type: 'tag' as const, values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'] } };
async function violaciones(el: HTMLElement) {
  const r = await axe.run(el, WCAG);
  return r.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`);
}

describe('PedidoPage', () => {
  let fixture: ComponentFixture<PedidoPage>;
  let api: jasmine.SpyObj<ApiService>;
  const el = () => fixture.nativeElement as HTMLElement;
  const escribir = (sel: string, valor: string) => { const i = el().querySelector<HTMLInputElement>(sel)!; i.value = valor; i.dispatchEvent(new Event('input')); i.dispatchEvent(new Event('blur')); };

  beforeEach(async () => {
    api = jasmine.createSpyObj<ApiService>('ApiService', ['asesora', 'registrarPedido', 'iniciarSesion']);
    api.asesora.and.returnValue(of(asesora));
    await TestBed.configureTestingModule({ imports: [PedidoPage], providers: [{ provide: ApiService, useValue: api }] }).compileComponents();
    TestBed.inject(SesionService).iniciar('tok', 'A-118230');
    fixture = TestBed.createComponent(PedidoPage);
    fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges();
  });
  afterEach(() => TestBed.inject(SesionService).cerrar());

  it('muestra datos y cupo de la asesora autenticada y precarga entrega y celular', () => {
    expect(el().textContent).toContain('Luz Marina Restrepo Gil');
    expect(el().textContent).toContain('450.000');
    expect(el().querySelector<HTMLInputElement>('#direccion')!.value).toBe('Cra 50 # 45-12, Bello');
  });

  it('sin violaciones WCAG 2.2 AA (axe-core): estado inicial', async () => {
    expect(await violaciones(el())).toEqual([]);
  });

  it('sin violaciones WCAG 2.2 AA con errores de cliente y resumen de errores', async () => {
    el().querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    fixture.detectChanges(); await new Promise((r) => setTimeout(r));
    expect(el().querySelector('[aria-live] .alerta')).toBeTruthy();
    expect(document.activeElement?.hasAttribute('aria-live')).toBeTrue(); // el foco va al resumen
    expect(el().querySelector('#codigo-0')!.getAttribute('aria-invalid')).toBe('true');
    expect(el().querySelector('#codigo-0')!.getAttribute('aria-describedby')).toBe('e-codigo-0');
    expect(api.registrarPedido).not.toHaveBeenCalled(); // no se llama al servidor con datos inválidos
    expect(await violaciones(el())).toEqual([]);
  });

  it('el error 422 del servidor aparece junto al campo que lo causa', async () => {
    api.registrarPedido.and.returnValue(throwError(() => new HttpErrorResponse({ status: 422,
      error: { errores: [{ campo: 'lineas[0].cantidad', codigo: 'MAXIMO_AYUDA_VENTAS', mensaje: 'Las ayudas de ventas admiten máximo 2 unidades.' }] } })));
    escribir('#codigo-0', '90001'); escribir('#cantidad-0', '3');
    el().querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    fixture.detectChanges();
    expect(el().querySelector('#e-cantidad-0')!.textContent).toContain('máximo 2 unidades');
    expect(el().querySelector('#cantidad-0')!.getAttribute('aria-describedby')).toBe('e-cantidad-0');
    expect(await violaciones(el())).toEqual([]);
  });

  it('al registrar muestra el resumen que devuelve la API y actualiza el cupo', async () => {
    api.registrarPedido.and.returnValue(of({ id: 'P-77', campana: '2027-03', valorCatalogo: 209700, ganancia: 32475, ayudasVentas: 6500, valorAPagar: 183725, cupoDisponible: 266275 }));
    escribir('#codigo-0', '20533'); escribir('#cantidad-0', '1');
    el().querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    fixture.detectChanges();
    expect(el().textContent).toContain('Pedido P-77 registrado');
    expect(el().textContent).toContain('183.725');
    expect(el().textContent).toContain('266.275');
    expect(el().querySelector('form')).toBeNull(); // un solo pedido por campaña
    expect(await violaciones(el())).toEqual([]);
  });

  it('reenvío tras fallo de red usa la misma clave; cambia si cambia el contenido', () => {
    api.registrarPedido.and.returnValue(throwError(() => new Error('timeout')));
    escribir('#codigo-0', '20533'); escribir('#cantidad-0', '1');
    const enviar = () => { el().querySelector<HTMLButtonElement>('button[type=submit]')!.click(); fixture.detectChanges(); };
    enviar(); enviar();
    const [k1, k2] = api.registrarPedido.calls.allArgs().map((a) => a[1]);
    expect(k1).toBe(k2);
    escribir('#cantidad-0', '2'); enviar();
    expect(api.registrarPedido.calls.mostRecent().args[1]).not.toBe(k1);
  });

  it('no guarda datos personales en el navegador (local/session storage, cookies, IndexedDB)', async () => {
    api.registrarPedido.and.returnValue(of({ id: 'P-1', campana: '2027-03', valorCatalogo: 1, ganancia: 0, ayudasVentas: 0, valorAPagar: 1, cupoDisponible: 1 }));
    escribir('#codigo-0', '20533'); escribir('#cantidad-0', '1');
    el().querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    fixture.detectChanges();
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
    expect(document.cookie).toBe('');
    const dbs = await indexedDB.databases();
    expect(dbs.filter((d) => !d.name?.startsWith('karma')).length).toBe(0);
  });

  it('al expirar la sesión se borran los datos personales de la pantalla', () => {
    TestBed.inject(SesionService).cerrar(true);
    fixture.detectChanges();
    expect(el().textContent).not.toContain('Luz Marina');
  });
});
