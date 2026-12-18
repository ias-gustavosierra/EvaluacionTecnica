import { FormArray, FormControl, FormGroup } from '@angular/forms';
import { aplicarErroresServidor, controlDe, limpiarErrorServidor } from './errores-servidor';

describe('errores del servidor junto al campo', () => {
  const linea = () => new FormGroup({ codigo: new FormControl('20533'), cantidad: new FormControl(1) });
  const mk = () => new FormGroup({ lineas: new FormArray([linea(), linea()]), direccionEntrega: new FormControl('x'), celularContacto: new FormControl('y') });

  it('resuelve lineas[1].cantidad al control correcto', () => {
    const f = mk();
    expect(controlDe(f, 'lineas[1].cantidad')).toBe((f.get('lineas') as FormArray).at(1).get('cantidad'));
    expect(controlDe(f, 'direccionEntrega')).toBe(f.get('direccionEntrega'));
    expect(controlDe(f, 'lineas[9].codigo')).toBeNull();
  });
  it('marca el mensaje en el campo y devuelve los que no tienen control', () => {
    const f = mk();
    const huerfanos = aplicarErroresServidor(f, [
      { campo: 'lineas[0].codigo', codigo: 'NO_EXISTE_EN_CATALOGO', mensaje: 'No existe' },
      { campo: 'lineas', codigo: 'CANTIDAD_LINEAS', mensaje: 'Entre 1 y 30' }]);
    expect((f.get('lineas') as FormArray).at(0).get('codigo')!.errors).toEqual({ servidor: 'No existe' });
    expect(huerfanos.length).toBe(1);
  });
  it('el error desaparece al editar', () => {
    const c = new FormControl('a'); c.setErrors({ servidor: 'm' });
    limpiarErrorServidor(c);
    expect(c.errors).toBeNull();
  });
});
