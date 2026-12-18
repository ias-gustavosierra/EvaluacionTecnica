import { AbstractControl, FormArray, FormGroup, ValidationErrors, ValidatorFn } from '@angular/forms';

/**
 * Reglas de 4.2 espejadas del servidor (mismos códigos de error que ValidadorPedido.cs).
 * No se valida existencia en catálogo ni el máximo de 2 unidades de ayudas de ventas: el contrato no expone
 * el catálogo, esas dos reglas las responde el servidor (422) junto al campo.
 */
export const MENSAJES: Record<string, string> = {
  REQUERIDO: 'Este campo es obligatorio.',
  FORMATO: 'Formato no válido.',
  LONGITUD: 'Longitud no válida.',
  ENTERO_REQUERIDO: 'La cantidad debe ser un número entero.',
  FUERA_DE_RANGO: 'La cantidad debe estar entre 1 y 24.',
  DUPLICADO: 'El código está repetido en el pedido.',
  NO_EXISTE_EN_CATALOGO: 'El código no existe en el catálogo de la campaña.',
  MAXIMO_AYUDA_VENTAS: 'Las ayudas de ventas admiten máximo 2 unidades.',
  CANTIDAD_LINEAS: 'El pedido debe tener entre 1 y 30 líneas.',
};

const err = (codigo: string): ValidationErrors => ({ [codigo]: true });

export const codigoProducto: ValidatorFn = (c) => {
  const v = String(c.value ?? '').trim();
  if (!v) return err('REQUERIDO');
  return /^\d{5}$/.test(v) ? null : { FORMATO: true };
};

export const cantidad: ValidatorFn = (c) => {
  const v = c.value;
  if (v === null || v === '' || v === undefined) return err('REQUERIDO');
  if (typeof v !== 'number' || !Number.isInteger(v)) return err('ENTERO_REQUERIDO');
  return v >= 1 && v <= 24 ? null : err('FUERA_DE_RANGO');
};

export const direccion: ValidatorFn = (c) => {
  const v = String(c.value ?? '').trim();
  if (!v) return err('REQUERIDO');
  return v.length >= 10 && v.length <= 120 ? null : err('LONGITUD');
};

export const celular: ValidatorFn = (c) => {
  const v = String(c.value ?? '');
  if (!v) return err('REQUERIDO');
  return /^3\d{9}$/.test(v) ? null : err('FORMATO');
};

/** 1 a 30 líneas y sin códigos repetidos (marca el control del código repetido, igual que el servidor). */
export const lineasValidas: ValidatorFn = (c: AbstractControl) => {
  const arr = c as FormArray;
  const vistos = new Set<string>();
  arr.controls.forEach((g) => {
    const ctl = (g as FormGroup).controls['codigo'];
    const v = String(ctl.value ?? '').trim();
    const errs = { ...(ctl.errors ?? {}) }; delete errs['DUPLICADO'];
    if (/^\d{5}$/.test(v) && vistos.has(v)) errs['DUPLICADO'] = true;
    else if (v) vistos.add(v);
    const nuevo = Object.keys(errs).length ? errs : null;
    if (JSON.stringify(nuevo) !== JSON.stringify(ctl.errors)) ctl.setErrors(nuevo);
  });
  return arr.length >= 1 && arr.length <= 30 ? null : err('CANTIDAD_LINEAS');
};

/** Primer mensaje legible de un control (cliente o servidor). */
export function mensajeDe(c: AbstractControl | null): string | null {
  if (!c || !c.errors || !(c.touched || c.dirty || c.errors['servidor'])) return null;
  if (c.errors['servidor']) return String(c.errors['servidor']);
  const cod = Object.keys(c.errors)[0];
  return MENSAJES[cod] ?? 'Valor no válido.';
}
