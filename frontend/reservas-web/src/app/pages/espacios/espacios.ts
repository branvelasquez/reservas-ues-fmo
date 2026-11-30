
import {
  Component,
  computed,
  signal,
  inject,
  OnInit
} from '@angular/core';

import { Observable } from 'rxjs';

import {
  CatalogosApiService,
  EspacioApi,
  EquipoApi,
  EstadoEspacio,
  EstadoEquipo,
  ActualizarEspacio,
  DatosEquipo
} from '../../core/services/catalogos-api.service';

import {
  BloqueosApiService,
  BloqueoApi,
  CrearBloqueo
} from '../../core/services/bloqueos-api.service';

type TipoEspacio = 'Laboratorio' | 'Aula de cómputo';

interface FormularioEspacio {

  nombre: string;
  ubicacion: string;
  encargado: string;
  capacidad: number | null;

}

interface FormularioEquipo {

  nombre: string;
  estado: EstadoEquipo;

}

interface FormularioBloqueo {

  fechaInicio: string;
  fechaFin: string;
  motivo: string;

}

@Component({
  selector: 'app-espacios',
  standalone: true,
  imports: [],
  templateUrl: './espacios.html',
  styleUrl: './espacios.css'
})
export class Espacios implements OnInit {

  private readonly api = inject(CatalogosApiService);

  private readonly apiBloqueos = inject(BloqueosApiService);

  protected readonly Number = Number;

  // Estados de carga y mensajes.
  protected readonly cargando = signal(false);

  protected readonly cargandoEquipos = signal(false);

  protected readonly cargandoBloqueos = signal(false);

  protected readonly procesando = signal(false);

  protected readonly mensajeError = signal('');

  protected readonly mensajeExito = signal('');

  protected readonly errorEquipos = signal('');

  protected readonly errorBloqueos = signal('');

  protected readonly mensajeBloqueo = signal('');

  // Filtros de búsqueda.
  protected readonly busqueda = signal('');

  protected readonly filtroTipo = signal('Todos');

  protected readonly filtroEstado = signal('Todos');

  protected readonly filtroBloqueos = signal('Todos');

  // Control de formularios.
  protected readonly mostrarFormulario = signal(false);

  protected readonly espacioEditando =
    signal<number | null>(null);

  protected readonly nuevoEquipo = signal(false);

  protected readonly equipoEditando =
    signal<number | null>(null);

  protected readonly mostrarCambioEstado = signal(false);

  protected readonly estadoDestino =
    signal<EstadoEspacio>('desactivado');

  // Control del módulo de bloqueos.
  protected readonly mostrarBloqueos = signal(false);

  protected readonly nuevoBloqueo = signal(false);

  protected readonly espacioBloqueando =
    signal<number | null>(null);

  protected readonly bloqueoDesactivando =
    signal<BloqueoApi | null>(null);

  // Datos obtenidos desde PostgreSQL.
  protected readonly espacios = signal<EspacioApi[]>([]);

  protected readonly equipos = signal<EquipoApi[]>([]);

  protected readonly bloqueos = signal<BloqueoApi[]>([]);

  private numeroConsultaEquipos = 0;

  private numeroConsultaEspacios = 0;

  private numeroConsultaBloqueos = 0;

  // Formulario de edición de espacios.
  protected readonly formulario = signal<FormularioEspacio>({

    nombre: '',
    ubicacion: '',
    encargado: '',
    capacidad: null

  });

  // Formulario de equipos.
  protected readonly equipoFormulario =
    signal<FormularioEquipo>({

      nombre: '',
      estado: 'disponible'

    });

  // Formulario de bloqueos temporales.
  protected readonly bloqueoFormulario =
    signal<FormularioBloqueo>({

      fechaInicio: '',
      fechaFin: '',
      motivo: ''

    });

  // Filtrar espacios.
  protected readonly espaciosFiltrados = computed(() => {

    const texto = this.busqueda().trim().toLowerCase();

    const tipo = this.filtroTipo();

    const estado = this.filtroEstado();

    return this.espacios().filter(espacio => {

      const nombreTipo =
        this.obtenerTipoVisible(espacio.nombre_tipo);

      const coincideTexto =

        espacio.nombre_espacio.toLowerCase().includes(texto) ||

        espacio.ubicacion_espacio.toLowerCase().includes(texto) ||

        nombreTipo.toLowerCase().includes(texto);

      const coincideTipo =

        tipo === 'Todos' ||
        nombreTipo === tipo;

      const coincideEstado =

        estado === 'Todos' ||

        (estado === 'activo' && espacio.activo) ||

        (estado === 'desactivado' && !espacio.activo);

      return coincideTexto &&
             coincideTipo &&
             coincideEstado;

    });

  });

  // Obtener el espacio seleccionado para edición.
  protected readonly espacioSeleccionado = computed(() => {

    const id = this.espacioEditando();

    return this.espacios().find(

      e => e.id_espacio === id

    ) ?? null;

  });

  // Obtener el espacio seleccionado para bloqueos.
  protected readonly espacioBloqueoSeleccionado = computed(() => {

    const id = this.espacioBloqueando();

    return this.espacios().find(

      e => e.id_espacio === id

    ) ?? null;

  });

  // Indicadores del módulo.
  protected readonly totalLaboratorios = computed(() =>

    this.espacios().filter(

      e => e.nombre_tipo === 'laboratorio'

    ).length

  );

  protected readonly totalAulas = computed(() =>

    this.espacios().filter(

      e => e.nombre_tipo === 'aula_computo'

    ).length

  );

  protected readonly totalActivos = computed(() =>

    this.espacios().filter(

      e => e.activo

    ).length

  );

  protected readonly totalDesactivados = computed(() =>

    this.espacios().filter(

      e => !e.activo

    ).length

  );

  protected readonly totalEquipos = computed(() =>

    this.espacios().reduce(

      (total, espacio) =>
        total + (espacio.total_equipos ?? 0),

      0

    )

  );

  // Indicadores de bloqueos.
  protected readonly totalBloqueos = computed(() =>

    this.bloqueos().length

  );

  protected readonly totalBloqueosVigentes = computed(() =>

    this.bloqueos().filter(

      b => this.obtenerEstadoBloqueo(b) === 'Vigente'

    ).length

  );

  protected readonly totalBloqueosProgramados = computed(() =>

    this.bloqueos().filter(

      b => this.obtenerEstadoBloqueo(b) === 'Programado'

    ).length

  );

  protected readonly bloqueosFiltrados = computed(() => {

    const filtro = this.filtroBloqueos();

    return this.bloqueos().filter(bloqueo => {

      return filtro === 'Todos' ||

        this.obtenerEstadoBloqueo(bloqueo) === filtro;

    });

  });

  ngOnInit(): void {

    this.cargarEspacios();

  }

  // Consultar espacios autorizados.
  cargarEspacios(): void {

    const consulta = ++this.numeroConsultaEspacios;

    this.cargando.set(true);

    this.mensajeError.set('');

    this.api.obtenerEspacios().subscribe({

      next: datos => {

        if (consulta !== this.numeroConsultaEspacios) {

          return;

        }

        this.espacios.set(datos);

        this.cargando.set(false);

      },

      error: err => {

        if (consulta !== this.numeroConsultaEspacios) {

          return;

        }

        this.espacios.set([]);

        this.cargando.set(false);

        this.mensajeError.set(

          err.error?.error ||
          'No se pudieron consultar los espacios.'

        );

      }

    });

  }

  // Actualizar datos del módulo.
  actualizarEspacios(): void {

    if (this.procesando()) {

      return;

    }

    this.cargarEspacios();

  }

  actualizarBusqueda(valor: string): void {

    this.busqueda.set(valor);

  }

  actualizarFiltro(valor: string): void {

    this.filtroTipo.set(valor);

  }

  actualizarFiltroEstado(valor: string): void {

    this.filtroEstado.set(valor);

  }

  limpiarFiltros(): void {

    this.busqueda.set('');

    this.filtroTipo.set('Todos');

    this.filtroEstado.set('Todos');

  }

  private limpiarMensajes(): void {

    this.mensajeError.set('');

    this.mensajeExito.set('');

  }

  // Abrir formulario de edición.
  abrirEdicion(espacio: EspacioApi): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    this.cerrarGestionBloqueos();

    this.espacioEditando.set(espacio.id_espacio);

    this.formulario.set({

      nombre: espacio.nombre_espacio,

      ubicacion: espacio.ubicacion_espacio,

      encargado: espacio.encargado ?? 'Sin encargado',

      capacidad: espacio.capacidad_espacio

    });

    this.mostrarFormulario.set(true);

    this.nuevoEquipo.set(false);

    this.equipoEditando.set(null);

    this.mostrarCambioEstado.set(false);

    this.cargarEquipos(espacio.id_espacio);

  }

  // Cerrar formulario de edición.
  cerrarEdicion(): void {

    if (this.procesando()) {

      return;

    }

    this.numeroConsultaEquipos++;

    this.mostrarFormulario.set(false);

    this.espacioEditando.set(null);

    this.nuevoEquipo.set(false);

    this.equipoEditando.set(null);

    this.mostrarCambioEstado.set(false);

    this.equipos.set([]);

    this.cargandoEquipos.set(false);

    this.errorEquipos.set('');

  }

  // Actualizar campos del espacio.
  actualizarCampo(

    campo: keyof FormularioEspacio,

    valor: string | number | null

  ): void {

    if (campo === 'encargado') {

      return;

    }

    this.formulario.update(actual => ({

      ...actual,

      [campo]: valor

    }));

  }

  // Guardar información del espacio.
  guardarEspacio(): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    const id = this.espacioEditando();

    const datos = this.formulario();

    if (!id) {

      this.mensajeError.set(

        'Debe seleccionar un espacio.'

      );

      return;

    }

    if (!datos.nombre.trim()) {

      this.mensajeError.set(

        'El nombre del espacio es obligatorio.'

      );

      return;

    }

    if (datos.nombre.trim().length > 100) {

      this.mensajeError.set(

        'El nombre no puede superar los 100 caracteres.'

      );

      return;

    }

    if (!datos.ubicacion.trim()) {

      this.mensajeError.set(

        'La ubicación es obligatoria.'

      );

      return;

    }

    if (datos.ubicacion.trim().length > 150) {

      this.mensajeError.set(

        'La ubicación no puede superar los 150 caracteres.'

      );

      return;

    }

    if (

      datos.capacidad === null ||

      !Number.isInteger(datos.capacidad) ||

      datos.capacidad <= 0

    ) {

      this.mensajeError.set(

        'La capacidad debe ser un número entero mayor que cero.'

      );

      return;

    }

    const solicitud: ActualizarEspacio = {

      nombre: datos.nombre.trim(),

      ubicacion: datos.ubicacion.trim(),

      capacidad: datos.capacidad

    };

    this.ejecutarOperacion(

      this.api.actualizarEspacio(id, solicitud),

      'Espacio actualizado correctamente.',

      'No se pudo actualizar el espacio.',

      () => {

        this.cerrarEdicion();

        this.cargarEspacios();

      }

    );

  }

  // Abrir confirmación de cambio de estado.
  abrirCambioEstado(espacio: EspacioApi): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    this.cerrarGestionBloqueos();

    this.espacioEditando.set(espacio.id_espacio);

    this.estadoDestino.set(

      espacio.activo ? 'desactivado' : 'activo'

    );

    this.mostrarCambioEstado.set(true);

  }

  cerrarCambioEstado(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarCambioEstado.set(false);

    if (!this.mostrarFormulario()) {

      this.espacioEditando.set(null);

    }

  }

  // Activar o desactivar un espacio.
  confirmarCambioEstado(): void {

    if (this.procesando()) {

      return;

    }

    const id = this.espacioEditando();

    if (!id) {

      return;

    }

    const estado = this.estadoDestino();

    this.ejecutarOperacion(

      this.api.cambiarEstadoEspacio(id, estado),

      estado === 'activo'

        ? 'Espacio activado correctamente.'

        : 'Espacio desactivado correctamente.',

      'No se pudo cambiar el estado del espacio.',

      () => {

        this.cerrarCambioEstado();

        this.cargarEspacios();

      }

    );

  }

  // Consultar equipos del espacio.
  cargarEquipos(idEspacio: number): void {

    const consulta = ++this.numeroConsultaEquipos;

    this.cargandoEquipos.set(true);

    this.errorEquipos.set('');

    this.equipos.set([]);

    this.api.obtenerEquipos(idEspacio).subscribe({

      next: datos => {

        if (

          consulta !== this.numeroConsultaEquipos ||

          this.espacioEditando() !== idEspacio

        ) {

          return;

        }

        this.equipos.set(datos);

        this.cargandoEquipos.set(false);

      },

      error: err => {

        if (

          consulta !== this.numeroConsultaEquipos ||

          this.espacioEditando() !== idEspacio

        ) {

          return;

        }

        this.cargandoEquipos.set(false);

        this.errorEquipos.set(

          err.error?.error ||

          'No se pudieron consultar los equipos.'

        );

      }

    });

  }

  // Abrir formulario de nuevo equipo.
  abrirNuevoEquipo(): void {

    if (this.procesando() || !this.espacioEditando()) {

      return;

    }

    this.limpiarMensajes();

    this.equipoEditando.set(null);

    this.equipoFormulario.set({

      nombre: '',

      estado: 'disponible'

    });

    this.nuevoEquipo.set(true);

  }

  // Abrir edición de equipo.
  abrirEdicionEquipo(equipo: EquipoApi): void {

    if (

      this.procesando() ||

      equipo.id_espacio !== this.espacioEditando()

    ) {

      return;

    }

    this.limpiarMensajes();

    this.equipoEditando.set(equipo.id_equipo);

    this.equipoFormulario.set({

      nombre: equipo.nombre,

      estado: equipo.estado

    });

    this.nuevoEquipo.set(true);

  }

  cerrarFormularioEquipo(): void {

    if (this.procesando()) {

      return;

    }

    this.nuevoEquipo.set(false);

    this.equipoEditando.set(null);

  }

  // Actualizar campos del equipo.
  actualizarEquipoCampo(

    campo: keyof FormularioEquipo,

    valor: string

  ): void {

    if (campo === 'nombre') {

      this.equipoFormulario.update(actual => ({

        ...actual,

        nombre: valor

      }));

    }

    else if (

      campo === 'estado' &&

      (

        valor === 'disponible' ||

        valor === 'danado' ||

        valor === 'fuera_de_servicio'

      )

    ) {

      this.equipoFormulario.update(actual => ({

        ...actual,

        estado: valor

      }));

    }

  }

  // Registrar o modificar equipo.
  guardarEquipo(): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    const idEspacio = this.espacioEditando();

    const idEquipo = this.equipoEditando();

    const datos = this.equipoFormulario();

    if (!idEspacio) {

      this.mensajeError.set(

        'Debe seleccionar un espacio.'

      );

      return;

    }

    if (!datos.nombre.trim()) {

      this.mensajeError.set(

        'El nombre del equipo es obligatorio.'

      );

      return;

    }

    if (datos.nombre.trim().length > 100) {

      this.mensajeError.set(

        'El nombre no puede superar los 100 caracteres.'

      );

      return;

    }

    const solicitud: DatosEquipo = {

      nombre: datos.nombre.trim(),

      estado: datos.estado

    };

    let operacion: Observable<unknown>;

    let mensaje: string;

    if (idEquipo !== null) {

      operacion = this.api.actualizarEquipo(

        idEspacio,

        idEquipo,

        solicitud

      );

      mensaje = 'Equipo actualizado correctamente.';

    }

    else {

      operacion = this.api.registrarEquipo(

        idEspacio,

        solicitud

      );

      mensaje = 'Equipo registrado correctamente.';

    }

    this.ejecutarOperacion(

      operacion,

      mensaje,

      'No se pudo guardar el equipo.',

      () => {

        this.cerrarFormularioEquipo();

        this.cargarEquipos(idEspacio);

        this.cargarEspacios();

      }

    );

  }

  // RF12: Eliminar un equipo registrado (DELETE).
  // El backend impide eliminarlo si tiene incidencias registradas,
  // para conservar el historial; en ese caso se debe cambiar su estado.
  eliminarEquipo(equipo: EquipoApi): void {

    const idEspacio = this.espacioEditando();

    if (!idEspacio || this.procesando()) {

      return;

    }

    if (!window.confirm(`¿Eliminar el equipo "${equipo.nombre}"?`)) {

      return;

    }

    this.ejecutarOperacion(

      this.api.eliminarEquipo(idEspacio, equipo.id_equipo),

      'Equipo eliminado correctamente.',

      'No se pudo eliminar el equipo.',

      () => {

        this.cerrarFormularioEquipo();

        this.cargarEquipos(idEspacio);

        this.cargarEspacios();

      }

    );

  }

  // ==========================================
  // GESTIÓN DE BLOQUEOS TEMPORALES
  // ==========================================

  // Abrir gestión de bloqueos del espacio.
  abrirGestionBloqueos(espacio: EspacioApi): void {

    if (this.procesando()) {

      return;

    }

    this.cerrarEdicion();

    this.limpiarMensajes();

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

    this.espacioBloqueando.set(espacio.id_espacio);

    this.filtroBloqueos.set('Todos');

    this.nuevoBloqueo.set(false);

    this.bloqueoDesactivando.set(null);

    this.mostrarBloqueos.set(true);

    this.cargarBloqueos(espacio.id_espacio);

  }

  // Cerrar gestión de bloqueos.
  cerrarGestionBloqueos(): void {

    if (this.procesando()) {

      return;

    }

    this.numeroConsultaBloqueos++;

    this.mostrarBloqueos.set(false);

    this.nuevoBloqueo.set(false);

    this.espacioBloqueando.set(null);

    this.bloqueoDesactivando.set(null);

    this.bloqueos.set([]);

    this.cargandoBloqueos.set(false);

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

  }

  // Consultar bloqueos activos e inactivos.
  cargarBloqueos(idEspacio: number): void {

    const consulta = ++this.numeroConsultaBloqueos;

    this.cargandoBloqueos.set(true);

    this.errorBloqueos.set('');

    this.bloqueos.set([]);

    this.apiBloqueos.obtenerBloqueos(

      idEspacio,

      true

    ).subscribe({

      next: datos => {

        if (

          consulta !== this.numeroConsultaBloqueos ||

          this.espacioBloqueando() !== idEspacio

        ) {

          return;

        }

        this.bloqueos.set(datos);

        this.cargandoBloqueos.set(false);

      },

      error: err => {

        if (

          consulta !== this.numeroConsultaBloqueos ||

          this.espacioBloqueando() !== idEspacio

        ) {

          return;

        }

        this.cargandoBloqueos.set(false);

        this.errorBloqueos.set(

          err.error?.error ||

          'No se pudieron consultar los bloqueos.'

        );

      }

    });

  }

  // Actualizar los bloqueos del espacio.
  actualizarBloqueos(): void {

    const id = this.espacioBloqueando();

    if (!id || this.procesando()) {

      return;

    }

    this.cargarBloqueos(id);

  }

  // Filtrar bloqueos por estado.
  actualizarFiltroBloqueos(valor: string): void {

    this.filtroBloqueos.set(valor);

  }

  // Abrir formulario de registro de bloqueo.
  abrirNuevoBloqueo(): void {

    const espacio = this.espacioBloqueoSeleccionado();

    if (this.procesando() || !espacio) {

      return;

    }

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

    if (!espacio.activo) {

      this.errorBloqueos.set(

        'No se puede bloquear un espacio desactivado.'

      );

      return;

    }

    this.bloqueoFormulario.set({

      fechaInicio: '',

      fechaFin: '',

      motivo: ''

    });

    this.bloqueoDesactivando.set(null);

    this.nuevoBloqueo.set(true);

  }

  // Cerrar formulario de nuevo bloqueo.
  cerrarFormularioBloqueo(): void {

    if (this.procesando()) {

      return;

    }

    this.nuevoBloqueo.set(false);

    this.errorBloqueos.set('');

  }

  // Actualizar campos del bloqueo.
  actualizarBloqueoCampo(

    campo: keyof FormularioBloqueo,

    valor: string

  ): void {

    if (this.procesando()) {

      return;

    }

    this.bloqueoFormulario.update(actual => ({

      ...actual,

      [campo]: valor

    }));

  }

  // Obtener fecha y hora local.
  obtenerFechaHoraActual(): string {

    const fecha = new Date();

    const anio = fecha.getFullYear();

    const mes = String(

      fecha.getMonth() + 1

    ).padStart(2, '0');

    const dia = String(

      fecha.getDate()

    ).padStart(2, '0');

    const hora = String(

      fecha.getHours()

    ).padStart(2, '0');

    const minuto = String(

      fecha.getMinutes()

    ).padStart(2, '0');

    return `${anio}-${mes}-${dia}T${hora}:${minuto}`;

  }

  // Registrar bloqueo temporal.
  guardarBloqueo(): void {

    if (this.procesando()) {

      return;

    }

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

    const espacio = this.espacioBloqueoSeleccionado();

    const datos = this.bloqueoFormulario();

    if (!espacio || !espacio.activo) {

      this.errorBloqueos.set(

        'Debe seleccionar un espacio activo.'

      );

      return;

    }

    if (!datos.fechaInicio || !datos.fechaFin) {

      this.errorBloqueos.set(

        'Debe ingresar la fecha y hora de inicio y finalización.'

      );

      return;

    }

    const inicio = new Date(datos.fechaInicio);

    const fin = new Date(datos.fechaFin);

    if (

      Number.isNaN(inicio.getTime()) ||

      Number.isNaN(fin.getTime())

    ) {

      this.errorBloqueos.set(

        'Las fechas ingresadas no son válidas.'

      );

      return;

    }

    if (datos.fechaInicio < this.obtenerFechaHoraActual()) {

      this.errorBloqueos.set(

        'La fecha de inicio no puede estar en el pasado.'

      );

      return;

    }

    if (fin.getTime() <= inicio.getTime()) {

      this.errorBloqueos.set(

        'La fecha final debe ser posterior a la fecha inicial.'

      );

      return;

    }

    const motivo = datos.motivo.trim();

    if (!motivo) {

      this.errorBloqueos.set(

        'El motivo del bloqueo es obligatorio.'

      );

      return;

    }

    if (motivo.length > 200) {

      this.errorBloqueos.set(

        'El motivo no puede superar los 200 caracteres.'

      );

      return;

    }

    const solicitud: CrearBloqueo = {

      idEspacio: espacio.id_espacio,

      fechaInicio: datos.fechaInicio,

      fechaFin: datos.fechaFin,

      motivoBloqueo: motivo

    };

    this.procesando.set(true);

    this.apiBloqueos.registrarBloqueo(solicitud).subscribe({

      next: respuesta => {

        this.procesando.set(false);

        this.nuevoBloqueo.set(false);

        this.mensajeBloqueo.set(

          respuesta.mensaje ||

          'Bloqueo registrado correctamente.'

        );

        this.cargarBloqueos(espacio.id_espacio);

      },

      error: err => {

        this.procesando.set(false);

        this.errorBloqueos.set(

          err.error?.error ||

          'No se pudo registrar el bloqueo.'

        );

      }

    });

  }

  // Solicitar confirmación para desactivar un bloqueo.
  abrirDesactivacionBloqueo(bloqueo: BloqueoApi): void {

    if (

      this.procesando() ||

      !bloqueo.activo ||

      bloqueo.id_espacio !== this.espacioBloqueando()

    ) {

      return;

    }

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

    this.nuevoBloqueo.set(false);

    this.bloqueoDesactivando.set(bloqueo);

  }

  // Cancelar desactivación.
  cancelarDesactivacionBloqueo(): void {

    if (this.procesando()) {

      return;

    }

    this.bloqueoDesactivando.set(null);

    this.errorBloqueos.set('');

  }

  // Confirmar desactivación del bloqueo.
  confirmarDesactivacionBloqueo(): void {

    if (this.procesando()) {

      return;

    }

    const bloqueo = this.bloqueoDesactivando();

    const idEspacio = this.espacioBloqueando();

    if (

      !bloqueo ||

      !idEspacio ||

      !bloqueo.activo ||

      bloqueo.id_espacio !== idEspacio

    ) {

      return;

    }

    this.errorBloqueos.set('');

    this.mensajeBloqueo.set('');

    this.procesando.set(true);

    this.apiBloqueos.desactivarBloqueo(

      bloqueo.id_bloqueo

    ).subscribe({

      next: respuesta => {

        this.procesando.set(false);

        this.bloqueoDesactivando.set(null);

        this.mensajeBloqueo.set(

          respuesta.mensaje ||

          'Bloqueo desactivado correctamente.'

        );

        this.cargarBloqueos(idEspacio);

      },

      error: err => {

        this.procesando.set(false);

        this.errorBloqueos.set(

          err.error?.error ||

          'No se pudo desactivar el bloqueo.'

        );

      }

    });

  }

  // Determinar el estado temporal del bloqueo.
  obtenerEstadoBloqueo(bloqueo: BloqueoApi): string {

    if (!bloqueo.activo) {

      return 'Desactivado';

    }

    const ahora = new Date().getTime();

    const inicio = new Date(

      bloqueo.fecha_inicio.replace(' ', 'T')

    ).getTime();

    const fin = new Date(

      bloqueo.fecha_fin.replace(' ', 'T')

    ).getTime();

    if (Number.isNaN(inicio) || Number.isNaN(fin)) {

      return 'Fecha inválida';

    }

    if (fin <= ahora) {

      return 'Finalizado';

    }

    if (inicio > ahora) {

      return 'Programado';

    }

    return 'Vigente';

  }

  // Formatear fecha y hora para mostrar en pantalla.
  formatearFechaBloqueo(valor: string): string {

    const fecha = new Date(

      valor.replace(' ', 'T')

    );

    if (Number.isNaN(fecha.getTime())) {

      return valor;

    }

    return fecha.toLocaleString('es-SV', {

      day: '2-digit',

      month: '2-digit',

      year: 'numeric',

      hour: '2-digit',

      minute: '2-digit'

    });

  }

  // ==========================================
  // OPERACIONES GENERALES
  // ==========================================

  private ejecutarOperacion(

    operacion: Observable<unknown>,

    mensajeExito: string,

    mensajeError: string,

    alFinalizar: () => void

  ): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    this.procesando.set(true);

    operacion.subscribe({

      next: () => {

        this.procesando.set(false);

        alFinalizar();

        this.mensajeExito.set(mensajeExito);

      },

      error: err => {

        this.procesando.set(false);

        this.mensajeError.set(

          err.error?.error || mensajeError

        );

      }

    });

  }

  // Mostrar tipo de espacio.
  obtenerTipoVisible(tipo: string): TipoEspacio | string {

    if (tipo === 'laboratorio') {

      return 'Laboratorio';

    }

    if (tipo === 'aula_computo') {

      return 'Aula de cómputo';

    }

    return tipo;

  }

  // Mostrar estado del espacio.
  obtenerEstadoVisible(activo: boolean): string {

    if (activo) {

      return 'Activo';

    }

    return 'Desactivado';

  }

  // Mostrar estado del equipo.
  obtenerEstadoEquipo(estado: EstadoEquipo): string {

    switch (estado) {

      case 'disponible':

        return 'Disponible';

      case 'danado':

        return 'Dañado';

      case 'fuera_de_servicio':

        return 'Fuera de servicio';

      default:

        return estado;

    }

  }

}
