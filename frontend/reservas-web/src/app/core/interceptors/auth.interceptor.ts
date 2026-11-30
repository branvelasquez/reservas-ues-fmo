import { inject } from '@angular/core';
import {
  HttpErrorResponse,
  HttpInterceptorFn
} from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';
import { environment } from '../../../environments/environment';

export const authInterceptor: HttpInterceptorFn = (req, next) => {

  const auth = inject(AuthService);

  const token = auth.getToken();

  const apiUrl = environment.apiUrl.replace(/\/+$/, '');

  // Verificar que la petición pertenece a nuestra API.
  const esPeticionApi =
    req.url === apiUrl ||
    req.url.startsWith(apiUrl + '/');

  // No adjuntar el token a servicios externos.
  if (!esPeticionApi || !token) {
    return next(req);
  }

  // Agregar el token JWT a la petición.
  const peticionAutenticada = req.clone({
    setHeaders: {
      Authorization: `Bearer ${token}`
    }
  });

  return next(peticionAutenticada).pipe(
    catchError((error: unknown) => {

      // Si el token expiró o el backend se reinició con otra clave,
      // se cierra la sesión local y se vuelve al inicio de sesión.
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        !req.url.includes('/auth/login')
      ) {
        auth.logout();
        window.location.reload();
      }

      return throwError(() => error);
    })
  );
};
