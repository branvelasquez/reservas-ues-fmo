
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

// Horario institucional obtenido desde PostgreSQL.
export interface HorarioApi {

  id_horario: number;
  id_espacio: number;
  nombre_espacio: string | null;
  asignatura: string;
  docente_titular: string;
  id_ciclo: number;
  nombre_ciclo: string | null;
  dia_semana: string;
  hora_inicio: string;
  hora_fin: string;

}

// Ciclo académico registrado en la base de datos.
export interface CicloApi {

  id_ciclo: number;
  nombre_ciclo: string;
  fecha_inicio: string;
  fecha_fin: string;

}

// Datos necesarios para registrar un ciclo académico.
export interface CrearCiclo {

  nombre: string;
  fechaInicio: string;
  fechaFin: string;

}

// Datos necesarios para registrar un horario.
export interface CrearHorario {

  idEspacio: number;
  asignatura: string;
  docenteTitular: string;
  idCiclo: number;
  horaInicio: string;
  horaFin: string;
  dias: number[];

}

// Datos necesarios para modificar un horario.
export interface ActualizarHorario {

  asignatura: string;
  docenteTitular: string;
  horaInicio: string;
  horaFin: string;
  dia: number;

}

// Respuesta del servidor al registrar horarios.
export interface RespuestaCrearHorario {

  mensaje: string;
  ids_horarios: number[];

}

@Injectable({
  providedIn: 'root'
})
export class HorariosApiService {

  private readonly http = inject(HttpClient);

  private readonly url = `${environment.apiUrl}/horarios`;

  // Consultar horarios institucionales.
  obtenerHorarios(
    idEspacio?: number,
    idCiclo?: number
  ): Observable<HorarioApi[]> {

    let params = new HttpParams();

    if (idEspacio !== undefined) {

      params = params.set('id_espacio', idEspacio);

    }

    if (idCiclo !== undefined) {

      params = params.set('id_ciclo', idCiclo);

    }

    return this.http.get<HorarioApi[]>(
      this.url,
      { params }
    );

  }

  // Consultar los ciclos académicos existentes.
  obtenerCiclos(): Observable<CicloApi[]> {

    return this.http.get<CicloApi[]>(
      `${this.url}/ciclos`
    );

  }

  // RF21: registrar un ciclo académico (solo encargados).
  registrarCiclo(
    datos: CrearCiclo
  ): Observable<CicloApi & { mensaje: string }> {

    return this.http.post<CicloApi & { mensaje: string }>(
      `${this.url}/ciclos`,
      datos
    );

  }

  // Registrar horarios institucionales.
  registrarHorario(
    datos: CrearHorario
  ): Observable<RespuestaCrearHorario> {

    return this.http.post<RespuestaCrearHorario>(
      this.url,
      datos
    );

  }

  // Modificar un horario institucional existente.
  actualizarHorario(
    idHorario: number,
    datos: ActualizarHorario
  ): Observable<unknown> {

    return this.http.put(
      `${this.url}/${idHorario}`,
      datos
    );

  }

}
