import '../core/locale';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../core/api.service';
import { Asesora, ErrorCampo, PedidoCreado, SolicitudPedido } from '../core/modelos';
import { SesionService } from '../core/sesion.service';
import { aplicarErroresServidor, limpiarErrorServidor } from './errores-servidor';
import { cantidad, celular, codigoProducto, direccion, lineasValidas, mensajeDe } from './validadores';

interface Resumen { campo: string; id: string; mensaje: string }

@Component({
  selector: 'app-pedido-page',
  imports: [ReactiveFormsModule, CurrencyPipe],
  templateUrl: './pedido-page.html',
})
export class PedidoPage implements OnInit {
  private fb = inject(FormBuilder);
  private api = inject(ApiService);
  private sesion = inject(SesionService);

  protected asesora = signal<Asesora | null>(null);
  protected enviando = signal(false);
  protected resultado = signal<PedidoCreado | null>(null);
  protected rechazo = signal<string | null>(null);
  protected falloRed = signal(false);
  protected resumen = signal<Resumen[]>([]);
  protected cargaFallida = signal(false);
  private resumenEl = viewChild<ElementRef<HTMLElement>>('resumenErrores');
  private resultadoEl = viewChild<ElementRef<HTMLElement>>('resultadoEl');

  protected form = this.fb.nonNullable.group({
    lineas: this.fb.array([this.nuevaLinea()], lineasValidas),
    direccionEntrega: ['', direccion],
    celularContacto: ['', celular],
  });
  protected mensajeDe = mensajeDe;

  // Idempotencia: la clave se conserva mientras la respuesta sea incierta (timeout / red) y el contenido no cambie.
  private intento: { clave: string; cuerpo: string } | null = null;

  constructor() {
    // Datos personales solo en memoria: al expirar la sesión se vacía todo.
    this.sesion.onExpira = () => { this.asesora.set(null); this.resultado.set(null); this.form.reset(); };
  }

  ngOnInit(): void {
    const codigo = this.sesion.codigo()!;
    this.api.asesora(codigo).subscribe({
      next: (a) => {
        this.asesora.set(a);
        this.form.patchValue({ direccionEntrega: a.direccionEntrega, celularContacto: a.celular });
      },
      error: () => this.cargaFallida.set(true),
    });
  }

  protected get lineas(): FormArray { return this.form.controls.lineas; }
  protected get puedeRegistrar(): boolean {
    const a = this.asesora();
    return !!a && a.estado === 'Activa' && !a.pedidoCampanaActual && !this.resultado();
  }

  private nuevaLinea() {
    return this.fb.group({ codigo: ['', codigoProducto], cantidad: [null as number | null, cantidad] });
  }

  protected agregarLinea(): void { if (this.lineas.length < 30) this.lineas.push(this.nuevaLinea()); }
  protected quitarLinea(i: number): void { if (this.lineas.length > 1) { this.lineas.removeAt(i); this.lineas.updateValueAndValidity(); } }
  protected alEditar(...c: (import('@angular/forms').AbstractControl | null)[]): void { c.forEach((x) => x && limpiarErrorServidor(x)); this.rechazo.set(null); }

  protected enviar(): void {
    if (this.enviando()) return;
    this.rechazo.set(null); this.falloRed.set(false);
    this.form.markAllAsTouched();
    this.lineas.updateValueAndValidity();
    if (this.form.invalid) { this.mostrarResumen(); return; }

    const v = this.form.getRawValue();
    const cuerpo: SolicitudPedido = {
      lineas: v.lineas.map((l: { codigo: string | null; cantidad: number | null }) => ({ codigo: (l.codigo ?? "").trim(), cantidad: l.cantidad })),
      direccionEntrega: v.direccionEntrega.trim(), celularContacto: v.celularContacto,
    };
    const huella = JSON.stringify(cuerpo);
    if (!this.intento || this.intento.cuerpo !== huella) this.intento = { clave: crypto.randomUUID(), cuerpo: huella };

    this.enviando.set(true);
    this.api.registrarPedido(cuerpo, this.intento.clave).subscribe({
      next: (p) => {
        this.enviando.set(false); this.intento = null; this.resultado.set(p);
        this.asesora.update((a) => (a ? { ...a, cupoDisponible: p.cupoDisponible, pedidoCampanaActual: p.id } : a));
        setTimeout(() => this.resultadoEl()?.nativeElement.focus());
      },
      error: (e: HttpErrorResponse | Error) => {
        this.enviando.set(false);
        if (e instanceof HttpErrorResponse && e.status === 422) {
          this.intento = null; // el servidor no creó nada: un nuevo envío es un intento nuevo
          const huerfanos = aplicarErroresServidor(this.form, (e.error?.errores ?? []) as ErrorCampo[]);
          this.mostrarResumen(huerfanos);
        } else if (e instanceof HttpErrorResponse && e.status === 409) {
          this.intento = null; this.rechazo.set(e.error?.mensaje ?? 'El pedido no pudo registrarse.');
          setTimeout(() => this.resumenEl()?.nativeElement.focus());
        } else if (e instanceof HttpErrorResponse && e.status === 401) {
          /* el interceptor cerró la sesión */
        } else {
          // Respuesta incierta: se conserva la clave; reenviar es seguro (el servidor devuelve el pedido ya creado).
          this.falloRed.set(true);
          setTimeout(() => this.resumenEl()?.nativeElement.focus());
        }
      },
    });
  }

  /** Resumen de errores enfocado + enlaces a cada campo (WCAG 3.3.1, 2.4.3). */
  private mostrarResumen(extra: ErrorCampo[] = []): void {
    const items: Resumen[] = [];
    const rec = (nombre: string, id: string, c: import('@angular/forms').AbstractControl) => {
      const m = mensajeDe(c); if (m && c.invalid) items.push({ campo: nombre, id, mensaje: m });
    };
    this.lineas.controls.forEach((g, i) => {
      const fg = g as import('@angular/forms').FormGroup;
      rec(`Línea ${i + 1}, código`, `codigo-${i}`, fg.controls['codigo']);
      rec(`Línea ${i + 1}, cantidad`, `cantidad-${i}`, fg.controls['cantidad']);
    });
    rec('Dirección de entrega', 'direccion', this.form.controls.direccionEntrega);
    rec('Celular de contacto', 'celular', this.form.controls.celularContacto);
    extra.forEach((e) => items.push({ campo: e.campo, id: 'lineas-titulo', mensaje: e.mensaje }));
    this.resumen.set(items);
    setTimeout(() => this.resumenEl()?.nativeElement.focus());
  }

  protected irA(id: string, ev: Event): void { ev.preventDefault(); document.getElementById(id)?.focus(); }
}
