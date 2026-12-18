import { HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { SesionService } from './sesion.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const sesion = inject(SesionService);
  const token = sesion.token;
  const r = token && !req.url.includes('/dev/token/') ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  return next(r).pipe(tap({
    next: (e) => { if (e instanceof HttpResponse) { const t = e.headers.get('X-Token'); if (t) sesion.actualizarToken(t); } },
    error: (e) => { if (e?.status === 401 && token) sesion.cerrar(true); },
  }));
};
