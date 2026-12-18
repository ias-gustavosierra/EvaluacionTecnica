import { InjectionToken } from '@angular/core';
export const API_URL = new InjectionToken<string>('API_URL', { providedIn: 'root', factory: () => 'http://localhost:5080' });
/** Política de seguridad: la sesión expira tras 5 min de inactividad; se avisa 1 min antes (WCAG 2.2.1). */
export const SESION = { inactividadMs: 5 * 60_000, avisoMs: 4 * 60_000, renovarCadaMs: 60_000 };
