
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

// Estados permitidos por PostgreSQL.
export type EstadoEspacio = 'activo' | 'desactivado';

export type EstadoEquipo =
  'disponible' |
  'danado' |
  'fuera_de_servicio';

// Información de los espacios.
export interface EspacioApi {

  id_espacio: number;
  nombre_espacio: string;
  ubicacion_espacio: string;
  capacidad_espacio: number;
  activo: boolean;
  nombre_tipo: string;
  encargado: string | null;

  estado?: EstadoEspacio;
  total_equipos?: number;
  equipos_disponibles?: number;

}

// Información de los equipos.
export interface EquipoApi {

  id_equipo: number;
  id_espacio: number;
  nombre: string;
  estado: EstadoEquipo;

}

// Información detallada de un espacio.
export interface DetalleEspacioApi extends EspacioApi {

  equipos: EquipoApi[];

}

// Datos para modificar un espacio.
export interface ActualizarEspacio {

  nombre: string;
  ubicacion: string;
  capacidad: number;

}

// Datos para registrar o modificar equipos.
export interface DatosEquipo {

  nombre: string;
  estado: EstadoEquipo;

}

@Injectable({
  providedIn: 'root'
})
export class CatalogosApiService {

  private readonly http = inject(HttpClient);

  private readonly url = environment.apiUrl;

  // Consultar los espacios registrados en PostgreSQL.
  obtenerEspacios(
    busqueda?: string,
    tipo?: string
  ): Observable<EspacioApi[]> {

    let params = new HttpParams();

    if (busqueda && busqueda.trim()) {

      params = params.set(
        'busqueda',
        busqueda.trim()
      );

    }

    if (tipo && tipo !== 'Todos') {

      params = params.set('tipo', tipo);

    }

    return this.http.get<EspacioApi[]>(
      `${this.url}/espacios`,
      { params }
    );

  }

  // Consultar los detalles de un espacio.
  obtenerEspacio(
    idEspacio: number
  ): Observable<DetalleEspacioApi> {

    return this.http.get<DetalleEspacioApi>(
      `${this.url}/espacios/${idEspacio}`
    );

  }

  // Modificar la información de un espacio.
  actualizarEspacio(
    idEspacio: number,
    datos: ActualizarEspacio
  ): Observable<unknown> {

    return this.http.put(
      `${this.url}/espacios/${idEspacio}`,
      datos
    );

  }

  // Activar o desactivar un espacio.
  cambiarEstadoEspacio(
    idEspacio: number,
    estado: EstadoEspacio
  ): Observable<unknown> {

    return this.http.patch(
      `${this.url}/espacios/${idEspacio}/estado`,
      { estado }
    );

  }

  // Consultar los equipos de un espacio.
  obtenerEquipos(
    idEspacio: number
  ): Observable<EquipoApi[]> {

    return this.http.get<EquipoApi[]>(
      `${this.url}/espacios/${idEspacio}/equipos`
    );

  }

  // Registrar un equipo en un espacio.
  registrarEquipo(
    idEspacio: number,
    datos: DatosEquipo
  ): Observable<unknown> {

    return this.http.post(
      `${this.url}/espacios/${idEspacio}/equipos`,
      datos
    );

  }

  // Modificar un equipo registrado.
  actualizarEquipo(
    idEspacio: number,
    idEquipo: number,
    datos: DatosEquipo
  ): Observable<unknown> {

    return this.http.put(
      `${this.url}/espacios/${idEspacio}/equipos/${idEquipo}`,
      datos
    );

  }

  // Eliminar un equipo sin incidencias registradas.
  eliminarEquipo(
    idEspacio: number,
    idEquipo: number
  ): Observable<unknown> {

    return this.http.delete(
      `${this.url}/espacios/${idEspacio}/equipos/${idEquipo}`
    );

  }

  // Consultar las carreras registradas.
  obtenerCarreras(): Observable<unknown> {

    return this.http.get(
      `${this.url}/reservas/carreras`
    );

  }

  // Consultar los estados de las solicitudes.
  obtenerEstados(): Observable<unknown> {

    return this.http.get(
      `${this.url}/reservas/estados`
    );

  }

}
