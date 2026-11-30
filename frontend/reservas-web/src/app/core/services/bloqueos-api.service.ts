
import { Injectable, inject } from '@angular/core';

import {
  HttpClient,
  HttpParams
} from '@angular/common/http';

import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

// Información del bloqueo obtenido desde la API.
export interface BloqueoApi {

  id_bloqueo: number;
  id_espacio: number;
  nombre_espacio: string;
  fecha_inicio: string;
  fecha_fin: string;
  motivo_bloqueo: string;
  activo: boolean;

}

// Datos necesarios para registrar un bloqueo.
export interface CrearBloqueo {

  idEspacio: number;
  fechaInicio: string;
  fechaFin: string;
  motivoBloqueo: string;

}

// Respuesta al registrar un bloqueo.
export interface RespuestaCrearBloqueo {

  mensaje: string;
  id_bloqueo: number;
  id_espacio: number;
  fecha_inicio: string;
  fecha_fin: string;
  motivo_bloqueo: string;
  activo: boolean;

}

// Respuesta al desactivar un bloqueo.
export interface RespuestaDesactivarBloqueo {

  mensaje: string;
  id_bloqueo: number;
  id_espacio: number;
  activo: boolean;

}

@Injectable({
  providedIn: 'root'
})
export class BloqueosApiService {

  private readonly http = inject(HttpClient);

  private readonly url =
    `${environment.apiUrl}/bloqueos`;

  // Consultar bloqueos de los espacios autorizados.
  obtenerBloqueos(
    idEspacio?: number,
    incluirInactivos: boolean = false
  ): Observable<BloqueoApi[]> {

    let params = new HttpParams();

    if (idEspacio !== undefined) {

      params = params.set(
        'id_espacio',
        idEspacio
      );

    }

    params = params.set(
      'incluir_inactivos',
      incluirInactivos
    );

    return this.http.get<BloqueoApi[]>(

      this.url,

      { params }

    );

  }

  // Registrar un nuevo bloqueo temporal.
  registrarBloqueo(
    datos: CrearBloqueo
  ): Observable<RespuestaCrearBloqueo> {

    return this.http.post<RespuestaCrearBloqueo>(

      this.url,

      datos

    );

  }

  // Desactivar un bloqueo sin eliminarlo.
  desactivarBloqueo(
    idBloqueo: number
  ): Observable<RespuestaDesactivarBloqueo> {

    return this.http.patch<RespuestaDesactivarBloqueo>(

      `${this.url}/${idBloqueo}/desactivar`,

      {}

    );

  }

}
