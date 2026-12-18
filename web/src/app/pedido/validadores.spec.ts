import { FormControl, FormGroup, FormArray } from '@angular/forms';
import { cantidad, celular, codigoProducto, direccion, lineasValidas, mensajeDe } from './validadores';

describe('validadores (espejo del servidor)', () => {
  const v = (fn: any, valor: unknown) => fn(new FormControl(valor));

  it('código: 5 dígitos', () => {
    expect(v(codigoProducto, '20533')).toBeNull();
    expect(v(codigoProducto, '2053')).toEqual({ FORMATO: true });
    expect(v(codigoProducto, 'abcde')).toEqual({ FORMATO: true });
    expect(v(codigoProducto, '')).toEqual({ REQUERIDO: true });
  });
  it('cantidad: entero de 1 a 24', () => {
    expect(v(cantidad, 1)).toBeNull();
    expect(v(cantidad, 24)).toBeNull();
    expect(v(cantidad, 0)).toEqual({ FUERA_DE_RANGO: true });
    expect(v(cantidad, 25)).toEqual({ FUERA_DE_RANGO: true });
    expect(v(cantidad, 1.5)).toEqual({ ENTERO_REQUERIDO: true });
    expect(v(cantidad, null)).toEqual({ REQUERIDO: true });
  });
  it('dirección: 10 a 120 caracteres', () => {
    expect(v(direccion, 'corta')).toEqual({ LONGITUD: true });
    expect(v(direccion, 'Cra 50 # 45-12, Bello')).toBeNull();
    expect(v(direccion, 'x'.repeat(121))).toEqual({ LONGITUD: true });
  });
  it('celular: 10 dígitos que empiezan por 3', () => {
    expect(v(celular, '3004182296')).toBeNull();
    expect(v(celular, '2004182296')).toEqual({ FORMATO: true });
    expect(v(celular, '300418229')).toEqual({ FORMATO: true });
  });
  it('líneas: sin códigos repetidos y entre 1 y 30', () => {
    const g = (c: string) => new FormGroup({ codigo: new FormControl(c, codigoProducto), cantidad: new FormControl(1, cantidad) });
    const arr = new FormArray([g('20533'), g('20533'), g('31102')], lineasValidas);
    arr.updateValueAndValidity();
    expect(arr.at(1).get('codigo')!.errors).toEqual({ DUPLICADO: true });
    expect(arr.at(2).get('codigo')!.errors).toBeNull();
    expect(new FormArray([], lineasValidas).errors).toEqual({ CANTIDAD_LINEAS: true });
    const treinta1 = new FormArray(Array.from({ length: 31 }, (_, i) => g(String(10000 + i))), lineasValidas);
    expect(treinta1.errors).toEqual({ CANTIDAD_LINEAS: true });
  });
  it('mensajeDe solo muestra errores tras interacción, salvo los del servidor', () => {
    const c = new FormControl('', codigoProducto);
    expect(mensajeDe(c)).toBeNull();
    c.markAsTouched();
    expect(mensajeDe(c)).toBe('Este campo es obligatorio.');
  });
});
