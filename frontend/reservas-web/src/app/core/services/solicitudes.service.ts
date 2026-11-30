
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap, map } from 'rxjs';

import {
  ReservasApiService,
  Reserva,
  CrearReserva,
  CambioPendiente
} from './reservas-api.service';

export type EstadoSolicitud =
  | 'Pendiente de revisión'
  | 'En revisión'
  | 'Aprobada'
  | 'Rechazada'
  | 'Cancelada';

export type UserRole =
  | 'administrador'
  | 'docente'
  | 'estudiante';

export type VistaSolicitudes =
  | 'administracion'
  | 'nueva'
  | 'mis';

export interface Solicitud {

  id: string;
  idSolicitud?: number;
  idEspacio?: number;
  idCarrera?: number | null;
  espacio: string;
  fecha: string;
  horaInicio: string;
  horaFin: string;
  carrera: string;
  asignatura: string;
  docente: string;
  participantes: number;
  motivo: string;
  tipoActividad: string;
  archivos: string[];
  estado: EstadoSolicitud;
  rolSolicitante: UserRole;
  solicitante?: string;
  motivoRechazo?: string;
  cambioPendiente?: CambioPendiente | null;

}

@Injectable({

  providedIn: 'root'

})
export class SolicitudesService {

  private readonly api = inject(ReservasApiService);

  private numeroConsulta = 0;

  readonly solicitudes = signal<Solicitud[]>([]);

  readonly cargando = signal(false);

  readonly error = signal('');

  // Consultar las solicitudes reales de la API.
  cargarSolicitudes(rol: UserRole): void {

    const consultaActual = ++this.numeroConsulta;

    this.cargando.set(true);

    this.error.set('');

    this.solicitudes.set([]);

    this.api.listar().pipe(

      map(datos => datos.map(reserva =>
        this.convertirSolicitud(reserva, rol)
      ))

    ).subscribe({

      next: listado => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        this.solicitudes.set(listado);

        this.cargando.set(false);

      },

      error: err => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        this.cargando.set(false);

        this.error.set(

          err.error?.error ||
          err.message ||
          'No se pudieron consultar las solicitudes.'

        );

      }

    });

  }

  // Adaptar la respuesta de la API al formato de Angular.
  private convertirSolicitud(

    reserva: Reserva,

    rol: UserRole

  ): Solicitud {

    return {

      id: `SOL-${String(reserva.idSolicitud).padStart(3, '0')}`,

      idSolicitud: reserva.idSolicitud,

      idEspacio: reserva.idEspacio,

      idCarrera: reserva.idCarrera,

      espacio: reserva.nombreEspacio,

      fecha: reserva.fecha,

      horaInicio: reserva.horaInicio.substring(0, 5),

      horaFin: reserva.horaFin.substring(0, 5),

      carrera: reserva.nombreCarrera,

      asignatura: reserva.asignatura,

      docente: reserva.docenteResponsable,

      participantes: reserva.participantes,

      motivo: reserva.motivo,

      tipoActividad: reserva.tipo,

      archivos: [],

      estado: this.convertirEstado(reserva.nombreEstado),

      rolSolicitante: rol,

      solicitante: reserva.solicitante,

      motivoRechazo: reserva.motivoDecision || undefined,

      cambioPendiente: reserva.cambioPendiente
        ? {

            idCambio: reserva.cambioPendiente.idCambio,

            nuevaFecha: reserva.cambioPendiente.nuevaFecha,

            nuevaHoraInicio:
              reserva.cambioPendiente.nuevaHoraInicio.substring(0, 5),

            nuevaHoraFin:
              reserva.cambioPendiente.nuevaHoraFin.substring(0, 5),

            estado: reserva.cambioPendiente.estado

          }
        : null

    };

  }

  // RF14: Adaptar los estados de la base de datos.
  private convertirEstado(nombre: string): EstadoSolicitud {

    const estado = nombre.trim().toLowerCase();

    switch (estado) {

      case 'pendiente':

      case 'pendiente de revisión':

        return 'Pendiente de revisión';

      case 'en revisión':

        return 'En revisión';

      case 'aprobada':

        return 'Aprobada';

      case 'rechazada':

        return 'Rechazada';

      case 'cancelada':

        return 'Cancelada';

      default:

        throw new Error(`Estado desconocido: ${nombre}`);

    }

  }

  // RF03: Registrar una solicitud en la base de datos.
  registrarSolicitud(

    datos: CrearReserva,

    rol: UserRole

  ): Observable<unknown> {

    return this.api.crear(datos).pipe(

      tap(() => this.cargarSolicitudes(rol))

    );

  }

  // RF08: Actualizar el estado de una solicitud.
  cambiarEstado(

    idSolicitud: number,

    idEstado: number,

    motivo: string,

    rol: UserRole

  ): Observable<unknown> {

    return this.api.cambiarEstado(

      idSolicitud,

      idEstado,

      motivo

    ).pipe(

      tap(() => this.cargarSolicitudes(rol))

    );

  }

  // RF09: Cancelar una reserva.
  cancelarSolicitud(

    idSolicitud: number,

    motivo: string,

    rol: UserRole

  ): Observable<unknown> {

    return this.api.cancelar(

      idSolicitud,

      motivo.trim()

    ).pipe(

      tap(() => this.cargarSolicitudes(rol))

    );

  }

  // RF09: Solicitar un cambio de fecha y horario.
  solicitarCambio(

    idSolicitud: number,

    nuevaFecha: string,

    nuevaHoraInicio: string,

    nuevaHoraFin: string,

    rol: UserRole

  ): Observable<unknown> {

    return this.api.solicitarCambio(

      idSolicitud,

      nuevaFecha,

      nuevaHoraInicio,

      nuevaHoraFin

    ).pipe(

      tap(() => this.cargarSolicitudes(rol))

    );

  }

  // RF09: Aprobar o rechazar un cambio de horario.
  resolverCambio(

    idSolicitud: number,

    idCambio: number,

    aprobar: boolean,

    motivo: string,

    rol: UserRole

  ): Observable<unknown> {

    return this.api.resolverCambio(

      idSolicitud,

      idCambio,

      aprobar,

      motivo.trim()

    ).pipe(

      tap(() => this.cargarSolicitudes(rol))

    );

  }

  // RF11 y RF13: Consultar el historial de una solicitud.
  consultarHistorial(

    idSolicitud: number

  ): Observable<unknown> {

    return this.api.historial(idSolicitud);

  }

  // Limpiar los datos al cerrar sesión.
  limpiarSolicitudes(): void {

    this.numeroConsulta++;

    this.solicitudes.set([]);

    this.error.set('');

    this.cargando.set(false);

  }

}
