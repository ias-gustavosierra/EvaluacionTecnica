import { AbstractControl, FormArray, FormGroup } from '@angular/forms';
import { ErrorCampo } from '../core/modelos';

/** Resuelve rutas del servidor ("lineas[1].cantidad", "direccionEntrega") al control correspondiente. */
export function controlDe(form: FormGroup, campo: string): AbstractControl | null {
  const m = /^lineas\[(\d+)\]\.(\w+)$/.exec(campo);
  if (m) return ((form.get('lineas') as FormArray).at(+m[1]) as FormGroup | undefined)?.get(m[2]) ?? null;
  const c = form.get(campo);
  return c instanceof FormArray ? null : c; // errores de la lista completa ('lineas') van al resumen
}

/** Marca cada error del servidor en su campo. Devuelve los que no tienen control (se muestran en el resumen). */
export function aplicarErroresServidor(form: FormGroup, errores: ErrorCampo[]): ErrorCampo[] {
  const huerfanos: ErrorCampo[] = [];
  for (const e of errores) {
    const c = controlDe(form, e.campo);
    if (!c) { huerfanos.push(e); continue; }
    c.setErrors({ servidor: e.mensaje });
    c.markAsTouched();
  }
  return huerfanos;
}

/** Un error de servidor desaparece cuando la persona edita el campo. */
export function limpiarErrorServidor(c: AbstractControl): void {
  if (c.errors?.['servidor']) { const { servidor, ...resto } = c.errors; c.setErrors(Object.keys(resto).length ? resto : null); }
}
