
import {
  Component,
  computed,
  signal,
  inject,
  OnInit
} from '@angular/core';

import { NgClass } from '@angular/common';

import {
  CatalogosApiService,
  EspacioApi
} from '../../core/services/catalogos-api.service';

import { ReservasApiService } from '../../core/services/reservas-api.service';

interface ReservaDisponibilidad {

  hora_inicio: string;
  hora_fin: string;
  codigo_estado: string;
  nombre_estado: string;
  solicitante: string;
  asignatura: string;
  motivo: string;

}

interface BloqueoDisponibilidad {

  id_bloqueo: number;
  motivo: string;
  inicio: string;
  fin: string;

}

interface HorarioInstitucional {

  id_horario: number;
  dia_semana: string;
  hora_inicio: string;
  hora_fin: string;
  asignatura: string;
  docente_titular: string;

}

interface RespuestaDisponibilidad {

  fecha: string;
  id_espacio: number;
  reservas: ReservaDisponibilidad[];
  bloqueos: BloqueoDisponibilidad[];
  horarios_institucionales: HorarioInstitucional[];

}

@Component({

  selector: 'app-disponibilidad',
  standalone: true,
  imports: [NgClass],
  templateUrl: './disponibilidad.html',
  styleUrl: './disponibilidad.css'

})
export class Disponibilidad implements OnInit {

  // El consumo de la API se realiza mediante servicios (HttpClient en core/services).
  private readonly reservasApi = inject(ReservasApiService);

  private readonly catalogosApi = inject(CatalogosApiService);

  private numeroConsulta = 0;

  protected readonly espaciosApi = signal<EspacioApi[]>([]);

  protected readonly espacioSeleccionado = signal('');

  protected readonly fechaSeleccionada = signal('');

  protected readonly consultaRealizada = signal(false);

  protected readonly cargando = signal(false);

  protected readonly cargandoEspacios = signal(false);

  protected readonly mensajeError = signal('');

  protected readonly reservasDelDia =
    signal<ReservaDisponibilidad[]>([]);

  protected readonly bloqueosDelDia =
    signal<BloqueoDisponibilidad[]>([]);

  protected readonly horariosInstitucionales =
    signal<HorarioInstitucional[]>([]);

  protected readonly espacios = computed(() =>

    this.espaciosApi()
      .filter(espacio => espacio.activo)

  );

  protected readonly reservasEnProceso = computed(() =>

    this.reservasDelDia().filter(reserva =>

      reserva.nombre_estado.toLowerCase() === 'pendiente' ||

      reserva.nombre_estado.toLowerCase() === 'pendiente de revisión' ||

      reserva.nombre_estado.toLowerCase() === 'en revisión'

    )

  );

  protected readonly reservasAprobadas = computed(() =>

    this.reservasDelDia().filter(reserva =>

      reserva.nombre_estado.toLowerCase() === 'aprobada'

    )

  );

  protected readonly nombreEspacioSeleccionado = computed(() => {

    const espacio = this.espaciosApi().find(item =>

      String(item.id_espacio) === this.espacioSeleccionado()

    );

    return espacio ? espacio.nombre_espacio : '';

  });

  // Cargar los espacios autorizados al iniciar el módulo.
  ngOnInit(): void {

    this.cargarEspacios();

  }

  cargarEspacios(): void {

    this.cargandoEspacios.set(true);

    this.mensajeError.set('');

    this.catalogosApi.obtenerEspacios().subscribe({

      next: datos => {

        this.espaciosApi.set(datos);

        this.cargandoEspacios.set(false);

      },

      error: error => {

        this.espaciosApi.set([]);

        this.cargandoEspacios.set(false);

        this.mensajeError.set(

          error.error?.error ||
          'No se pudieron consultar los espacios académicos.'

        );

      }

    });

  }

  actualizarEspacio(event: Event): void {

    const valor = (event.target as HTMLSelectElement).value;

    this.espacioSeleccionado.set(valor);

    this.limpiarResultados();

  }

  actualizarFecha(event: Event): void {

    const valor = (event.target as HTMLInputElement).value;

    this.fechaSeleccionada.set(valor);

    this.limpiarResultados();

  }

  puedeConsultar(): boolean {

    return !!this.espacioSeleccionado() &&

           !!this.fechaSeleccionada() &&

           !this.cargando() &&

           !this.cargandoEspacios();

  }

  // RF06: consultar disponibilidad desde el backend.
  consultarDisponibilidad(): void {

    if (!this.puedeConsultar()) {

      return;

    }

    this.limpiarResultados();

    const fecha = this.fechaSeleccionada();

    const fechaConsulta = new Date(`${fecha}T00:00:00`);

    const dia = fechaConsulta.getDay();

    // Validar la jornada de lunes a viernes.
    if (dia === 0 || dia === 6) {

      this.mensajeError.set(

        'Los espacios académicos solamente están disponibles de lunes a viernes.'

      );

      return;

    }

    const espacio = this.espaciosApi().find(item =>

      String(item.id_espacio) === this.espacioSeleccionado()

    );

    if (!espacio) {

      this.mensajeError.set(

        'Seleccioná un espacio académico válido.'

      );

      return;

    }

    this.cargando.set(true);

    const consultaActual = ++this.numeroConsulta;

    this.reservasApi.disponibilidad<RespuestaDisponibilidad>(

      espacio.id_espacio,

      fecha

    ).subscribe({

      next: respuesta => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        this.reservasDelDia.set(

          respuesta.reservas

        );

        this.bloqueosDelDia.set(

          respuesta.bloqueos

        );

        this.horariosInstitucionales.set(

          respuesta.horarios_institucionales

        );

        this.consultaRealizada.set(true);

        this.cargando.set(false);

      },

      error: error => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        this.cargando.set(false);

        this.consultaRealizada.set(false);

        this.mensajeError.set(

          error.error?.error ||
          'No se pudo consultar la disponibilidad del espacio.'

        );

      }

    });

  }

  limpiarResultados(): void {

    this.numeroConsulta++;

    this.consultaRealizada.set(false);

    this.cargando.set(false);

    this.mensajeError.set('');

    this.reservasDelDia.set([]);

    this.bloqueosDelDia.set([]);

    this.horariosInstitucionales.set([]);

  }

  limpiarFiltros(): void {

    this.espacioSeleccionado.set('');

    this.fechaSeleccionada.set('');

    this.limpiarResultados();

  }

  obtenerEstadoVisible(reserva: ReservaDisponibilidad): string {

    if (reserva.nombre_estado.toLowerCase() === 'aprobada') {

      return 'Ocupado';

    }

    return 'En proceso';

  }

  obtenerClaseEstado(reserva: ReservaDisponibilidad): string {

    if (reserva.nombre_estado.toLowerCase() === 'aprobada') {

      return 'occupied';

    }

    return 'pending';

  }

  formatearFecha(fecha: string): string {

    return new Date(`${fecha}T00:00:00`).toLocaleDateString(

      'es-SV',

      {

        weekday: 'long',

        day: 'numeric',

        month: 'long',

        year: 'numeric'

      }

    );

  }

  formatearHora(hora: string): string {

    const [horas, minutos] = hora.split(':').map(Number);

    const periodo = horas >= 12 ? 'p. m.' : 'a. m.';

    const hora12 = horas % 12 || 12;

    return `${hora12}:${String(minutos).padStart(2, '0')} ${periodo}`;

  }

  formatearFechaHora(fecha: string): string {

    return new Date(fecha).toLocaleString('es-SV');

  }

}
