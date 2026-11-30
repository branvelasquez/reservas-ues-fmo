
import {
  Component,
  computed,
  signal,
  inject,
  OnInit
} from '@angular/core';

import {
  CatalogosApiService,
  EspacioApi
} from '../../core/services/catalogos-api.service';

import { ReservasApiService } from '../../core/services/reservas-api.service';
import { forkJoin } from 'rxjs';

interface DiaCalendario {

  fecha: string;
  numero: number;
  mesActual: boolean;
  esHoy: boolean;
  seleccionado: boolean;
  tieneReservas: boolean;
  tieneEnProceso: boolean;
  tieneAprobadas: boolean;
  esFinDeSemana: boolean;

}

interface ReservaCalendario {

  id_solicitud: number;
  id_espacio: number;
  nombre_espacio: string;
  fecha: string;
  hora_inicio: string;
  hora_fin: string;
  nombre_estado: string;

}

interface ResumenDia {

  fecha: string;
  total: number;

}

interface RespuestaCalendario {

  fecha: string;
  reservas: ReservaCalendario[];
  dias_con_reserva: ResumenDia[];

}

@Component({

  selector: 'app-calendario',
  standalone: true,
  imports: [],
  templateUrl: './calendario.html',
  styleUrl: './calendario.css'

})
export class Calendario implements OnInit {

  // El consumo de la API se realiza mediante servicios (HttpClient en core/services).
  private readonly reservasApi = inject(ReservasApiService);

  private readonly catalogosApi = inject(CatalogosApiService);

  private readonly hoy = new Date();

  private numeroConsulta = 0;

  protected readonly anio = signal(this.hoy.getFullYear());

  protected readonly mes = signal(this.hoy.getMonth());

  protected readonly fechaSeleccionada = signal(

    this.formatearFecha(this.hoy)

  );

  protected readonly espacioSeleccionado = signal('Todos los espacios');

  protected readonly espaciosApi = signal<EspacioApi[]>([]);

  protected readonly cargando = signal(false);

  protected readonly cargandoEspacios = signal(false);

  protected readonly mensajeError = signal('');

  protected readonly reservasDelDia = signal<ReservaCalendario[]>([]);

  protected readonly resumenMensual = signal<ResumenDia[]>([]);

  protected readonly espacios = computed(() => [

    'Todos los espacios',

    ...this.espaciosApi()
      .filter(espacio => espacio.activo)
      .map(espacio => espacio.nombre_espacio)

  ]);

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

  protected readonly nombreMes = computed(() => {

    const fecha = new Date(this.anio(), this.mes(), 1);

    return new Intl.DateTimeFormat('es-SV', {

      month: 'long',

      year: 'numeric'

    }).format(fecha);

  });

  // Construir el calendario mensual.
  protected readonly dias = computed<DiaCalendario[]>(() => {

    const anio = this.anio();

    const mes = this.mes();

    const primerDia = new Date(anio, mes, 1);

    const desplazamiento = (primerDia.getDay() + 6) % 7;

    const resumen = this.resumenMensual();

    return Array.from({ length: 42 }, (_, indice) => {

      const fecha = new Date(

        anio,

        mes,

        indice - desplazamiento + 1

      );

      const fechaTexto = this.formatearFecha(fecha);

      const registro = resumen.find(

        dia => dia.fecha === fechaTexto

      );

      const seleccionado = fechaTexto === this.fechaSeleccionada();

      return {

        fecha: fechaTexto,

        numero: fecha.getDate(),

        mesActual: fecha.getMonth() === mes,

        esHoy: fechaTexto === this.formatearFecha(this.hoy),

        seleccionado: seleccionado,

        tieneReservas: registro !== undefined && registro.total > 0,

        tieneEnProceso:

          seleccionado && this.reservasEnProceso().length > 0,

        tieneAprobadas:

          seleccionado && this.reservasAprobadas().length > 0,

        esFinDeSemana:

          fecha.getDay() === 0 || fecha.getDay() === 6

      };

    });

  });

  protected readonly fechaSeleccionadaTexto = computed(() => {

    const fecha = this.convertirFecha(this.fechaSeleccionada());

    return new Intl.DateTimeFormat('es-SV', {

      weekday: 'long',

      day: 'numeric',

      month: 'long',

      year: 'numeric'

    }).format(fecha);

  });

  // Cargar los espacios cuando inicia el componente.
  ngOnInit(): void {

    this.cargarEspacios();

  }

  cargarEspacios(): void {

    this.cargandoEspacios.set(true);

    this.mensajeError.set('');

    this.catalogosApi.obtenerEspacios().subscribe({

      next: datos => {

        this.espaciosApi.set(

          datos.filter(espacio => espacio.activo)

        );

        this.cargandoEspacios.set(false);

        this.cargarCalendario();

      },

      error: error => {

        this.cargandoEspacios.set(false);

        this.espaciosApi.set([]);

        this.mensajeError.set(

          error.error?.error ||
          'No se pudieron consultar los espacios académicos.'

        );

      }

    });

  }

  // RF06 y RF07.
  // Consultar las reservas reales desde la API.
  cargarCalendario(): void {

    const consultaActual = ++this.numeroConsulta;

    this.cargando.set(true);

    this.mensajeError.set('');

    this.reservasDelDia.set([]);

    this.resumenMensual.set([]);

    const espaciosAutorizados = this.espaciosApi();

    if (espaciosAutorizados.length === 0) {

      this.cargando.set(false);

      return;

    }

    let espaciosConsultar: EspacioApi[];

    if (this.espacioSeleccionado() === 'Todos los espacios') {

      espaciosConsultar = espaciosAutorizados;

    } else {

      espaciosConsultar = espaciosAutorizados.filter(

        espacio => espacio.nombre_espacio === this.espacioSeleccionado()

      );

    }

    if (espaciosConsultar.length === 0) {

      this.cargando.set(false);

      this.mensajeError.set('No se encontró el espacio seleccionado.');

      return;

    }

    const fecha = this.fechaSeleccionada();

    const peticiones = espaciosConsultar.map(espacio => {

      return this.reservasApi.calendario<RespuestaCalendario>(

        espacio.id_espacio,

        fecha

      );

    });

    // Consultar únicamente los espacios autorizados.
    forkJoin(peticiones).subscribe({

      next: respuestas => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        const reservas: ReservaCalendario[] = [];

        const resumen = new Map<string, number>();

        respuestas.forEach(respuesta => {

          respuesta.reservas.forEach(reserva => {

            reservas.push(reserva);

          });

          respuesta.dias_con_reserva.forEach(dia => {

            const totalAnterior = resumen.get(dia.fecha) || 0;

            resumen.set(

              dia.fecha,

              totalAnterior + dia.total

            );

          });

        });

        reservas.sort((a, b) =>

          a.hora_inicio.localeCompare(b.hora_inicio)

        );

        this.reservasDelDia.set(reservas);

        this.resumenMensual.set(

          Array.from(resumen.entries()).map(([fecha, total]) => ({

            fecha: fecha,

            total: total

          }))

        );

        this.cargando.set(false);

      },

      error: error => {

        if (consultaActual !== this.numeroConsulta) {

          return;

        }

        this.cargando.set(false);

        this.mensajeError.set(

          error.error?.error ||
          'No se pudo consultar el calendario de reservas.'

        );

      }

    });

  }

  private formatearFecha(fecha: Date): string {

    const anio = fecha.getFullYear();

    const mes = String(fecha.getMonth() + 1).padStart(2, '0');

    const dia = String(fecha.getDate()).padStart(2, '0');

    return `${anio}-${mes}-${dia}`;

  }

  private convertirFecha(valor: string): Date {

    const [anio, mes, dia] = valor.split('-').map(Number);

    return new Date(anio, mes - 1, dia);

  }

  cambiarMes(direccion: number): void {

    const nuevaFecha = new Date(

      this.anio(),

      this.mes() + direccion,

      1

    );

    this.anio.set(nuevaFecha.getFullYear());

    this.mes.set(nuevaFecha.getMonth());

    this.fechaSeleccionada.set(

      this.formatearFecha(nuevaFecha)

    );

    this.cargarCalendario();

  }

  irAHoy(): void {

    const fechaActual = new Date();

    this.anio.set(fechaActual.getFullYear());

    this.mes.set(fechaActual.getMonth());

    this.fechaSeleccionada.set(

      this.formatearFecha(fechaActual)

    );

    this.cargarCalendario();

  }

  seleccionarDia(fecha: string): void {

    this.fechaSeleccionada.set(fecha);

    const fechaReal = this.convertirFecha(fecha);

    this.anio.set(fechaReal.getFullYear());

    this.mes.set(fechaReal.getMonth());

    this.cargarCalendario();

  }

  actualizarEspacio(valor: string): void {

    this.espacioSeleccionado.set(valor);

    this.cargarCalendario();

  }

  obtenerEstadoVisible(reserva: ReservaCalendario): string {

    return reserva.nombre_estado.toLowerCase() === 'aprobada'

      ? 'Ocupado'

      : 'En proceso';

  }

  obtenerClaseEstado(reserva: ReservaCalendario): string {

    return reserva.nombre_estado.toLowerCase() === 'aprobada'

      ? 'occupied'

      : 'pending';

  }

  formatearHora(hora: string): string {

    const [horas, minutos] = hora.split(':').map(Number);

    const periodo = horas >= 12 ? 'p. m.' : 'a. m.';

    const hora12 = horas % 12 || 12;

    return `${hora12}:${String(minutos).padStart(2, '0')} ${periodo}`;

  }

}
