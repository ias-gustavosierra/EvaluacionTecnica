import { TestBed, fakeAsync, tick, discardPeriodicTasks } from '@angular/core/testing';
import { SesionService } from './sesion.service';

describe('SesionService (5 min de inactividad)', () => {
  let s: SesionService;
  beforeEach(() => { s = TestBed.inject(SesionService); s.renovarEnServidor = () => {}; });

  it('avisa al minuto 4 y expira al minuto 5 borrando el token y llamando onExpira', fakeAsync(() => {
    let borrado = false; s.onExpira = () => (borrado = true);
    s.iniciar('tok', 'A-1');
    tick(4 * 60_000 - 1); expect(s.aviso()).toBeFalse();
    tick(1); expect(s.aviso()).toBeTrue();
    tick(60_000);
    expect(s.activa()).toBeFalse(); expect(s.expirada()).toBeTrue(); expect(s.token).toBeNull(); expect(borrado).toBeTrue();
  }));

  it('la actividad del usuario reinicia el reloj; "seguir en sesión" quita el aviso y renueva', fakeAsync(() => {
    let renovaciones = 0; s.renovarEnServidor = () => renovaciones++;
    s.iniciar('tok', 'A-1');
    tick(4 * 60_000); expect(s.aviso()).toBeTrue();
    s.extender(); expect(s.aviso()).toBeFalse(); expect(renovaciones).toBe(1);
    tick(4 * 60_000 - 1); expect(s.activa()).toBeTrue();
    s.cerrar(); discardPeriodicTasks();
  }));
});
