import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface LoginResponse {
  token: string;
  user: {
    idUsuario: number;
    nombreUsuario: string;
    correoUsuario: string;
    idRol: number;
    nombreRol: string;
  };
}

export interface RegisterBody {
  nombreUsuario: string;
  correoUsuario: string;
  idRol: number;
  idCarrera?: number | null;
  idArea?: number | null;
}

export interface CarreraDto {
  idCarrera: number;
  nombre: string;
}

export interface AreaDto {
  idArea: number;
  nombre: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/auth`;
  private readonly catalogos = `${environment.apiUrl}/catalogos`;

  login(correo: string, contrasenia: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${this.base}/login`, { correo, contrasenia }).pipe(
      tap(res => {
        localStorage.setItem('token', res.token);
        localStorage.setItem('user', JSON.stringify(res.user));
      })
    );
  }

  register(body: RegisterBody): Observable<{ message: string; user: unknown }> {
    return this.http.post<{ message: string; user: unknown }>(`${this.base}/solicitar-acceso`, body);
  }

  confirmarCorreo(correo: string, codigo: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/confirmar-correo`, { correo, codigo });
  }

  establecerContrasena(correo: string, codigo: string, contrasenia: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/establecer-contrasena`, {
      correo,
      codigo,
      contrasenia
    });
  }

  reenviarCodigo(correo: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/reenviar-codigo`, { correo });
  }

  getCarreras(): Observable<CarreraDto[]> {
    return this.http.get<CarreraDto[]>(`${this.catalogos}/carreras`);
  }

  getAreas(): Observable<AreaDto[]> {
    return this.http.get<AreaDto[]>(`${this.catalogos}/areas`);
  }

  health(): Observable<{ ok: boolean; roles: number; carreras: number; areas: number; usuarios: number }> {
    return this.http.get<{ ok: boolean; roles: number; carreras: number; areas: number; usuarios: number }>(
      `${this.catalogos}/health`
    );
  }

  logout(): void {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
  }

  getToken(): string | null {
    return localStorage.getItem('token');
  }

  isLoggedIn(): boolean {
    return !!this.getToken() && !this.tokenExpirado();
  }

  // Usuario guardado al iniciar sesión (solo datos de sesión).
  getUsuario(): LoginResponse['user'] | null {
    const datos = localStorage.getItem('user');

    if (!datos) {
      return null;
    }

    try {
      return JSON.parse(datos) as LoginResponse['user'];
    } catch {
      return null;
    }
  }

  // Revisar la fecha de expiración del JWT (claim exp).
  tokenExpirado(): boolean {
    const token = this.getToken();

    if (!token) {
      return true;
    }

    try {
      const parte = token.split('.')[1];
      const base64 = parte.replace(/-/g, '+').replace(/_/g, '/');
      const datos = JSON.parse(atob(base64)) as { exp?: number };

      return !datos.exp || datos.exp * 1000 <= Date.now();
    } catch {
      return true;
    }
  }
}
