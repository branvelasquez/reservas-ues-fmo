
import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

// Datos necesarios para crear una solicitud.
export interface CrearReserva {

  idEspacio: number;
  idCarrera: number | null;
  fecha: string;
  horaInicio: string;
  horaFin: string;
  asignatura: string;
  docenteResponsable: string;
  participantes: number;
  motivo: string;
  tipo: string | null;

}

// Datos de un cambio de horario pendiente.
export interface CambioPendiente {

  idCambio: number;
  nuevaFecha: string;
  nuevaHoraInicio: string;
  nuevaHoraFin: string;
  estado: string;

}

// Datos devueltos por la API.
export interface Reserva {

  idSolicitud: number;
  idEspacio: number;
  idCarrera: number | null;
  asignatura: string;
  docenteResponsable: string;
  motivo: string;
  tipo: string;
  fecha: string;
  horaInicio: string;
  horaFin: string;
  participantes: number;
  idEstado: number;
  codigoEstado: string;
  nombreEstado: string;
  nombreEspacio: string;
  nombreCarrera: string;
  solicitante: string;
  motivoDecision: string | null;
  cambioPendiente: CambioPendiente | null;

}

@Injectable({
  providedIn: 'root'
})
export class ReservasApiService {

  private readonly http = inject(HttpClient);

  private readonly url =
    `${environment.apiUrl}/reservas`;

  // Consultar las solicitudes autorizadas para el usuario.
  listar(
    estado?: string,
    busqueda?: string
  ): Observable<Reserva[]> {

    let params = new HttpParams();

    if (estado && estado !== 'Todos') {
      params = params.set('estado', estado);
    }

    if (busqueda && busqueda.trim()) {
      params = params.set('busqueda', busqueda.trim());
    }

    return this.http.get<Reserva[]>(
      this.url,
      { params }
    );
  }

  // Registrar una solicitud en PostgreSQL.
  crear(datos: CrearReserva): Observable<unknown> {

    return this.http.post(
      this.url,
      datos
    );
  }

  // Cambiar el estado de una solicitud.
  cambiarEstado(
    id: number,
    idEstado: number,
    motivo: string
  ): Observable<unknown> {

    return this.http.patch(
      `${this.url}/${id}/estado`,
      {
        idEstado,
        motivo
      }
    );
  }

  // Cancelar una solicitud.
  cancelar(
    id: number,
    motivo: string
  ): Observable<unknown> {

    return this.http.post(
      `${this.url}/${id}/cancelar`,
      {
        motivo
      }
    );
  }

  // Solicitar un cambio de horario.
  solicitarCambio(
    id: number,
    nuevaFecha: string,
    nuevaHoraInicio: string,
    nuevaHoraFin: string
  ): Observable<unknown> {

    return this.http.post(
      `${this.url}/${id}/cambio`,
      {
        nuevaFecha,
        nuevaHoraInicio,
        nuevaHoraFin
      }
    );
  }

  // Aprobar o rechazar un cambio de horario.
  resolverCambio(
    id: number,
    idCambio: number,
    aprobar: boolean,
    motivo: string
  ): Observable<unknown> {

    return this.http.post(
      `${this.url}/${id}/cambios/${idCambio}/decision`,
      {
        aprobar,
        motivo
      }
    );
  }

  // Consultar el historial de una solicitud.
  historial(id: number): Observable<unknown> {

    return this.http.get(
      `${this.url}/${id}/historial`
    );
  }

  // Consultar los estados existentes.
  obtenerEstados(): Observable<unknown> {

    return this.http.get(
      `${this.url}/estados`
    );
  }

  // Consultar las carreras disponibles.
  obtenerCarreras(): Observable<unknown> {

    return this.http.get(
      `${this.url}/carreras`
    );
  }

  // RF06: disponibilidad de un espacio en una fecha
  // (reservas, bloqueos y horarios institucionales).
  disponibilidad<T>(
    idEspacio: number,
    fecha: string
  ): Observable<T> {

    const params = new HttpParams()
      .set('id_espacio', idEspacio)
      .set('fecha', fecha);

    return this.http.get<T>(
      `${this.url}/disponibilidad`,
      { params }
    );
  }

  // RF06 y RF07: reservas del día y resumen mensual de un espacio.
  calendario<T>(
    idEspacio: number,
    fecha: string
  ): Observable<T> {

    const params = new HttpParams()
      .set('fecha', fecha)
      .set('id_espacio', idEspacio);

    return this.http.get<T>(
      `${this.url}/calendario`,
      { params }
    );
  }
}
