
import {
  Component,
  computed,
  signal,
  Input,
  OnChanges,
  SimpleChanges,
  inject
} from '@angular/core';

import { FormsModule } from '@angular/forms';
import { NgClass } from '@angular/common';
import { Observable } from 'rxjs';

import {
  SolicitudesService,
  Solicitud,
  EstadoSolicitud,
  UserRole,
  VistaSolicitudes
} from '../../core/services/solicitudes.service';

import {
  CatalogosApiService,
  EspacioApi
} from '../../core/services/catalogos-api.service';

interface FormularioSolicitud {
  espacio: string;
  fecha: string;
  horaInicio: string;
  horaFin: string;
  carrera: string;
  asignatura: string;
  docente: string;
  participantes: number | null;
  motivo: string;
  tipoActividad: string;
}

interface FormularioCambio {
  nuevaFecha: string;
  nuevaHoraInicio: string;
  nuevaHoraFin: string;
}

interface HistorialEstado {
  idHistorial: number;
  usuario: string;
  nombreEstadoAnterior: string | null;
  nombreEstadoNuevo: string;
  motivo: string | null;
  fechaHora: string;
}

interface DecisionHistorial {
  idDecision: number;
  tipoDecision: string;
  encargado: string;
  resultado: string;
  motivo: string | null;
  fechaHora: string;
}

interface CambioHistorial {
  idCambio: number;
  nuevaFecha: string;
  nuevaHoraInicio: string;
  nuevaHoraFin: string;
  estado: string;
  fechaSolicitud: string;
}

interface HistorialSolicitud {
  idSolicitud: number;
  historialEstados: HistorialEstado[];
  decisiones: DecisionHistorial[];
  cambiosHorario: CambioHistorial[];
}

@Component({
  selector: 'app-solicitudes',
  standalone: true,
  imports: [FormsModule, NgClass],
  templateUrl: './solicitudes.html',
  styleUrl: './solicitudes.css'
})
export class Solicitudes implements OnChanges {

  private readonly solicitudesService =
    inject(SolicitudesService);

  private readonly catalogosApi =
    inject(CatalogosApiService);

  @Input() userRole: UserRole = 'administrador';

  @Input() vista: VistaSolicitudes = 'administracion';

  protected readonly espaciosApi =
    signal<EspacioApi[]>([]);

  protected readonly carrerasApi = signal<{
    id_carrera: number;
    nombre: string;
  }[]>([]);

  protected readonly procesando = signal(false);

  protected readonly mensajeExito = signal('');

  protected readonly mensajeError = signal('');

  protected readonly errorConsulta =
    this.solicitudesService.error;

  protected readonly cargando =
    this.solicitudesService.cargando;

  protected readonly solicitudes =
    this.solicitudesService.solicitudes;

  // Ventanas del módulo.
  protected readonly mostrarFormulario = signal(false);

  protected readonly mostrarDetalle = signal(false);

  protected readonly mostrarRechazo = signal(false);

  protected readonly mostrarCancelacion = signal(false);

  protected readonly mostrarCambio = signal(false);

  protected readonly mostrarDecisionCambio = signal(false);

  protected readonly mostrarHistorial = signal(false);

  protected readonly solicitudSeleccionada =
    signal<Solicitud | null>(null);

  protected readonly motivoRechazo = signal('');

  protected readonly motivoCancelacion = signal('');

  protected readonly motivoDecisionCambio = signal('');

  protected readonly aprobarCambio = signal(true);

  protected readonly historial =
    signal<HistorialSolicitud | null>(null);

  protected readonly cargandoHistorial = signal(false);

  protected readonly errorHistorial = signal('');

  private numeroConsultaHistorial = 0;

  protected readonly busqueda = signal('');

  protected readonly estadoFiltro =
    signal<EstadoSolicitud | 'Todos'>('Todos');

  protected readonly archivosSeleccionados =
    signal<File[]>([]);

  protected readonly estados = [
    'Todos',
    'Pendiente de revisión',
    'En revisión',
    'Aprobada',
    'Rechazada',
    'Cancelada'
  ] as const;

  protected formulario: FormularioSolicitud =
    this.crearFormularioVacio();

  protected formularioCambio: FormularioCambio = {
    nuevaFecha: '',
    nuevaHoraInicio: '',
    nuevaHoraFin: ''
  };

  protected get espacios(): string[] {

    return this.espaciosApi()
      .filter(espacio => espacio.activo)
      .map(espacio => espacio.nombre_espacio);

  }

  protected get esAdministrador(): boolean {

    return this.userRole === 'administrador';

  }

  protected get esVistaNueva(): boolean {

    return this.vista === 'nueva';

  }

  protected get esVistaMisSolicitudes(): boolean {

    return this.vista === 'mis';

  }

  protected get tituloModulo(): string {

    if (this.esAdministrador) {

      return 'Gestión de solicitudes';

    }

    return this.esVistaNueva
      ? 'Nueva solicitud de reserva'
      : 'Mis solicitudes';

  }

  protected get descripcionModulo(): string {

    if (this.esAdministrador) {

      return 'Consultá, revisá y gestioná las solicitudes de reserva institucionales.';

    }

    if (this.userRole === 'docente') {

      return 'Registrá solicitudes y consultá el estado de tus reservas como docente.';

    }

    return 'Registrá solicitudes y consultá el estado de tus reservas como estudiante.';

  }

  // Filtrar las solicitudes reales.
  protected readonly solicitudesFiltradas = computed(() => {

    const texto = this.busqueda().trim().toLowerCase();

    const estado = this.estadoFiltro();

    return this.solicitudes().filter(solicitud => {

      const coincideEstado =
        estado === 'Todos' ||
        solicitud.estado === estado;

      const coincideBusqueda =
        !texto ||
        solicitud.id.toLowerCase().includes(texto) ||
        (solicitud.espacio || '').toLowerCase().includes(texto) ||
        (solicitud.carrera || '').toLowerCase().includes(texto) ||
        (solicitud.asignatura || '').toLowerCase().includes(texto) ||
        (solicitud.docente || '').toLowerCase().includes(texto) ||
        (solicitud.solicitante || '').toLowerCase().includes(texto);

      return coincideEstado && coincideBusqueda;

    });

  });

  protected readonly totalSolicitudes = computed(
    () => this.solicitudesFiltradas().length
  );

  protected readonly pendientes = computed(
    () => this.contarPorEstado('Pendiente de revisión')
  );

  protected readonly enRevision = computed(
    () => this.contarPorEstado('En revisión')
  );

  protected readonly aprobadas = computed(
    () => this.contarPorEstado('Aprobada')
  );

  protected readonly rechazadas = computed(
    () => this.contarPorEstado('Rechazada')
  );

  protected readonly canceladas = computed(
    () => this.contarPorEstado('Cancelada')
  );

  protected readonly cambiosPendientes = computed(
    () => this.solicitudes().filter(
      solicitud => !!solicitud.cambioPendiente
    ).length
  );

  // Cargar datos al ingresar al módulo.
  ngOnChanges(changes: SimpleChanges): void {

    if (changes['vista'] || changes['userRole']) {

      this.cerrarVentanas();

      this.solicitudesService.cargarSolicitudes(
        this.userRole
      );

      this.cargarCatalogos();

    }

    if (changes['vista'] || changes['userRole']) {

      if (this.esVistaNueva && !this.esAdministrador) {

        this.abrirFormulario();

      } else {

        this.mostrarFormulario.set(false);

      }

    }

  }

  actualizarSolicitudes(): void {

    this.solicitudesService.cargarSolicitudes(
      this.userRole
    );

  }

  // Consultar catálogos mediante la API.
  private cargarCatalogos(): void {

    this.catalogosApi.obtenerEspacios().subscribe({

      next: datos => {

        this.espaciosApi.set(datos);

      },

      error: () => {

        this.espaciosApi.set([]);

        this.mensajeError.set(
          'No se pudieron consultar los espacios.'
        );

      }

    });

    this.catalogosApi.obtenerCarreras().subscribe({

      next: datos => {

        this.carrerasApi.set(datos as {
          id_carrera: number;
          nombre: string;
        }[]);

      },

      error: () => {

        this.carrerasApi.set([]);

        this.mensajeError.set(
          'No se pudieron consultar las carreras.'
        );

      }

    });

  }

  private crearFormularioVacio(): FormularioSolicitud {

    return {

      espacio: '',
      fecha: '',
      horaInicio: '',
      horaFin: '',
      carrera: '',
      asignatura: '',
      docente: '',
      participantes: null,
      motivo: '',
      tipoActividad: ''

    };

  }

  private contarPorEstado(
    estado: EstadoSolicitud
  ): number {

    return this.solicitudesFiltradas().filter(
      solicitud => solicitud.estado === estado
    ).length;

  }

  private limpiarMensajes(): void {

    this.mensajeError.set('');
    this.mensajeExito.set('');

  }

  private cerrarVentanas(): void {

    this.mostrarFormulario.set(false);
    this.mostrarDetalle.set(false);
    this.mostrarRechazo.set(false);
    this.mostrarCancelacion.set(false);
    this.mostrarCambio.set(false);
    this.mostrarDecisionCambio.set(false);
    this.mostrarHistorial.set(false);

    this.solicitudSeleccionada.set(null);

    this.motivoRechazo.set('');
    this.motivoCancelacion.set('');
    this.motivoDecisionCambio.set('');

    this.numeroConsultaHistorial++;

    this.historial.set(null);
    this.cargandoHistorial.set(false);
    this.errorHistorial.set('');

  }

  abrirFormulario(): void {

    if (this.esAdministrador || this.procesando()) {

      return;

    }

    this.cerrarVentanas();

    this.formulario = this.crearFormularioVacio();

    this.archivosSeleccionados.set([]);

    this.limpiarMensajes();

    this.mostrarFormulario.set(true);

  }

  cerrarFormulario(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarFormulario.set(false);

    this.mensajeError.set('');

  }

  actualizarBusqueda(valor: string): void {

    this.busqueda.set(valor);

  }

  actualizarEstado(valor: string): void {

    this.estadoFiltro.set(
      valor as EstadoSolicitud | 'Todos'
    );

  }

  // Validar los archivos seleccionados.
  actualizarArchivos(event: Event): void {

    const input = event.target as HTMLInputElement;

    const archivos = Array.from(input.files ?? []);

    if (archivos.length > 3) {

      this.mensajeError.set(
        'Solo podés adjuntar un máximo de 3 archivos.'
      );

      input.value = '';

      this.archivosSeleccionados.set([]);

      return;

    }

    const tiposPermitidos = [
      'application/pdf',
      'image/jpeg',
      'image/png'
    ];

    const archivoInvalido = archivos.find(archivo =>

      !tiposPermitidos.includes(archivo.type) ||
      archivo.size > 5 * 1024 * 1024

    );

    if (archivoInvalido) {

      this.mensajeError.set(
        'Los archivos deben ser PDF, JPG o PNG y pesar máximo 5 MB cada uno.'
      );

      input.value = '';

      this.archivosSeleccionados.set([]);

      return;

    }

    this.mensajeError.set('');

    this.archivosSeleccionados.set(archivos);

  }

  quitarArchivo(indice: number): void {

    this.archivosSeleccionados.update(archivos =>
      archivos.filter((_, i) => i !== indice)
    );

  }

  // Validar fechas y jornada institucional.
  private validarHorario(
    fecha: string,
    horaInicio: string,
    horaFin: string,
    exigirDiaFuturo: boolean = true
  ): string {

    if (!fecha || !horaInicio || !horaFin) {

      return 'Completá la fecha y las horas solicitadas.';

    }

    const fechaSolicitada = new Date(
      `${fecha}T00:00:00`
    );

    const hoy = new Date();

    hoy.setHours(0, 0, 0, 0);

    if (Number.isNaN(fechaSolicitada.getTime())) {

      return 'La fecha ingresada no es válida.';

    }

    if (fechaSolicitada < hoy) {

      return 'No se permiten fechas pasadas.';

    }

    if (
      exigirDiaFuturo &&
      fechaSolicitada.getTime() === hoy.getTime()
    ) {

      return 'La fecha de la reserva debe ser futura.';

    }

    const diaSemana = fechaSolicitada.getDay();

    if (diaSemana === 0 || diaSemana === 6) {

      return 'Solo se permiten reservas de lunes a viernes.';

    }

    const formatoHora = /^([01]\d|2[0-3]):[0-5]\d$/;

    if (
      !formatoHora.test(horaInicio) ||
      !formatoHora.test(horaFin)
    ) {

      return 'El horario ingresado no es válido.';

    }

    if (horaFin <= horaInicio) {

      return 'La hora de finalización debe ser posterior a la hora de inicio.';

    }

    const horarioMatutino =
      horaInicio >= '07:00' &&
      horaFin <= '12:00';

    const horarioVespertino =
      horaInicio >= '13:00' &&
      horaFin <= '16:00';

    if (!horarioMatutino && !horarioVespertino) {

      return 'El horario permitido es de 7:00 a 12:00 o de 13:00 a 16:00.';

    }

    const inicio = new Date(
      `${fecha}T${horaInicio}:00`
    );

    if (inicio <= new Date()) {

      return 'La hora de inicio ya ha pasado.';

    }

    return '';

  }

  // Ejecutar operaciones contra el backend.
  private ejecutarOperacion(
    operacion: Observable<unknown>,
    mensajeCorrecto: string,
    mensajeIncorrecto: string
  ): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensajes();

    this.procesando.set(true);

    operacion.subscribe({

      next: () => {

        this.procesando.set(false);

        this.cerrarVentanas();

        this.mensajeExito.set(mensajeCorrecto);

      },

      error: err => {

        this.procesando.set(false);

        this.mensajeError.set(
          err.error?.error ||
          mensajeIncorrecto
        );

      }

    });

  }

  // RF03: Registrar una solicitud real.
  registrarSolicitud(): void {

    if (this.procesando() || this.esAdministrador) {

      return;

    }

    this.limpiarMensajes();

    const datos = this.formulario;

    if (
      !datos.espacio ||
      !datos.fecha ||
      !datos.horaInicio ||
      !datos.horaFin ||
      !datos.carrera.trim() ||
      !datos.asignatura.trim() ||
      !datos.docente.trim() ||
      !datos.motivo.trim() ||
      !datos.participantes ||
      datos.participantes < 1 ||
      !Number.isInteger(datos.participantes)
    ) {

      this.mensajeError.set(
        'Completá correctamente todos los campos obligatorios.'
      );

      return;

    }

    const errorHorario = this.validarHorario(
      datos.fecha,
      datos.horaInicio,
      datos.horaFin
    );

    if (errorHorario) {

      this.mensajeError.set(errorHorario);

      return;

    }

    const espacio = this.espaciosApi().find(
      item =>
        item.activo &&
        item.nombre_espacio === datos.espacio
    );

    if (!espacio) {

      this.mensajeError.set(
        'Seleccioná un espacio válido y activo.'
      );

      return;

    }

    if (datos.participantes > espacio.capacidad_espacio) {

      this.mensajeError.set(
        `La capacidad máxima es de ${espacio.capacidad_espacio} participantes.`
      );

      return;

    }

    const carrera = this.carrerasApi().find(
      item => item.nombre === datos.carrera
    );

    if (!carrera) {

      this.mensajeError.set(
        'Seleccioná una carrera válida.'
      );

      return;

    }

    if (this.archivosSeleccionados().length > 0) {

      this.mensajeError.set(
        'Los archivos adjuntos todavía no están disponibles.'
      );

      return;

    }

    const fechaSolicitada = new Date(
      `${datos.fecha}T00:00:00`
    );

    const hoy = new Date();

    hoy.setHours(0, 0, 0, 0);

    const diferenciaDias = Math.round(
      (fechaSolicitada.getTime() - hoy.getTime()) /
      86400000
    );

    this.ejecutarOperacion(

      this.solicitudesService.registrarSolicitud({

        idEspacio: espacio.id_espacio,

        idCarrera: carrera.id_carrera,

        fecha: datos.fecha,

        horaInicio: datos.horaInicio,

        horaFin: datos.horaFin,

        asignatura: datos.asignatura.trim(),

        docenteResponsable: datos.docente.trim(),

        participantes: datos.participantes,

        motivo: datos.motivo.trim(),

        tipo: diferenciaDias === 1
          ? 'excepcional'
          : 'ordinaria'

      }, this.userRole),

      'Solicitud registrada correctamente.',

      'No se pudo registrar la solicitud.'

    );

  }

  // Mostrar los datos de una solicitud.
  abrirDetalle(solicitud: Solicitud): void {

    if (this.procesando()) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.mostrarDetalle.set(true);

  }

  cerrarDetalle(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarDetalle.set(false);

    this.solicitudSeleccionada.set(null);

  }

  // RF08: Iniciar revisión.
  iniciarRevision(solicitud: Solicitud): void {

    if (
      !this.esAdministrador ||
      solicitud.estado !== 'Pendiente de revisión'
    ) {

      return;

    }

    this.actualizarEstadoSolicitud(
      solicitud.id,
      'En revisión'
    );

  }

  // RF08: Aprobar una solicitud.
  aprobarSolicitud(solicitud: Solicitud): void {

    if (
      !this.esAdministrador ||
      solicitud.estado !== 'En revisión'
    ) {

      return;

    }

    this.actualizarEstadoSolicitud(
      solicitud.id,
      'Aprobada'
    );

  }

  abrirRechazo(solicitud: Solicitud): void {

    if (
      !this.esAdministrador ||
      this.procesando() ||
      solicitud.estado !== 'En revisión'
    ) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.motivoRechazo.set('');

    this.mostrarRechazo.set(true);

  }

  cerrarRechazo(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarRechazo.set(false);

    this.motivoRechazo.set('');

    this.mensajeError.set('');

    this.solicitudSeleccionada.set(null);

  }

  // RF08: Rechazar indicando el motivo.
  rechazarSolicitud(): void {

    if (!this.esAdministrador || this.procesando()) {

      return;

    }

    const solicitud = this.solicitudSeleccionada();

    const motivo = this.motivoRechazo().trim();

    if (
      !solicitud ||
      solicitud.estado !== 'En revisión'
    ) {

      return;

    }

    if (!motivo) {

      this.mensajeError.set(
        'Debés indicar el motivo del rechazo.'
      );

      return;

    }

    this.actualizarEstadoSolicitud(
      solicitud.id,
      'Rechazada',
      motivo
    );

  }

  private actualizarEstadoSolicitud(
    id: string,
    nuevoEstado: EstadoSolicitud,
    motivo: string = ''
  ): void {

    if (!this.esAdministrador || this.procesando()) {

      return;

    }

    const solicitud = this.solicitudes().find(
      item => item.id === id
    );

    if (!solicitud?.idSolicitud) {

      this.mensajeError.set(
        'No se encontró la solicitud.'
      );

      return;

    }

    let idEstado = 0;

    if (nuevoEstado === 'En revisión') {

      idEstado = 2;

    } else if (nuevoEstado === 'Aprobada') {

      idEstado = 3;

    } else if (nuevoEstado === 'Rechazada') {

      idEstado = 4;

    }

    if (idEstado === 0) {

      return;

    }

    this.ejecutarOperacion(

      this.solicitudesService.cambiarEstado(
        solicitud.idSolicitud,
        idEstado,
        motivo,
        this.userRole
      ),

      'Estado actualizado correctamente.',

      'No se pudo actualizar el estado.'

    );

  }

  // RF09: Verificar si puede cancelar una reserva.
  puedeCancelar(solicitud: Solicitud): boolean {

    // Se pueden cancelar solicitudes pendientes, en revisión o aprobadas
    // (mismas reglas que sp_cancelar_solicitud en PostgreSQL).
    return !this.esAdministrador &&
      !!solicitud.idSolicitud &&
      (
        solicitud.estado === 'Aprobada' ||
        solicitud.estado === 'Pendiente de revisión' ||
        solicitud.estado === 'En revisión'
      );

  }

  // RF09: Abrir formulario de cancelación.
  abrirCancelacion(solicitud: Solicitud): void {

    if (
      !this.puedeCancelar(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.motivoCancelacion.set('');

    this.mostrarCancelacion.set(true);

  }

  cerrarCancelacion(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarCancelacion.set(false);

    this.motivoCancelacion.set('');

    this.solicitudSeleccionada.set(null);

    this.mensajeError.set('');

  }

  // RF09: Cancelar mediante el backend.
  confirmarCancelacion(): void {

    const solicitud = this.solicitudSeleccionada();

    if (
      !solicitud?.idSolicitud ||
      !this.puedeCancelar(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    const motivo = this.motivoCancelacion().trim();

    if (!motivo) {

      this.mensajeError.set(
        'Debés indicar el motivo de la cancelación.'
      );

      return;

    }

    this.ejecutarOperacion(

      this.solicitudesService.cancelarSolicitud(
        solicitud.idSolicitud,
        motivo,
        this.userRole
      ),

      'Reserva cancelada correctamente.',

      'No se pudo cancelar la reserva.'

    );

  }

  // RF09: Verificar si puede solicitar un cambio.
  puedeSolicitarCambio(solicitud: Solicitud): boolean {

    return !this.esAdministrador &&
      !!solicitud.idSolicitud &&
      solicitud.estado === 'Aprobada' &&
      !solicitud.cambioPendiente;

  }

  abrirCambio(solicitud: Solicitud): void {

    if (
      !this.puedeSolicitarCambio(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.formularioCambio = {

      nuevaFecha: solicitud.fecha,

      nuevaHoraInicio: solicitud.horaInicio,

      nuevaHoraFin: solicitud.horaFin

    };

    this.mostrarCambio.set(true);

  }

  cerrarCambio(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarCambio.set(false);

    this.solicitudSeleccionada.set(null);

    this.mensajeError.set('');

  }

  // RF09: Registrar solicitud de cambio de horario.
  confirmarCambio(): void {

    const solicitud = this.solicitudSeleccionada();

    if (
      !solicitud?.idSolicitud ||
      !this.puedeSolicitarCambio(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    const datos = this.formularioCambio;

    const errorHorario = this.validarHorario(
      datos.nuevaFecha,
      datos.nuevaHoraInicio,
      datos.nuevaHoraFin,
      false
    );

    if (errorHorario) {

      this.mensajeError.set(errorHorario);

      return;

    }

    if (
      datos.nuevaFecha === solicitud.fecha &&
      datos.nuevaHoraInicio === solicitud.horaInicio &&
      datos.nuevaHoraFin === solicitud.horaFin
    ) {

      this.mensajeError.set(
        'Debés modificar la fecha o el horario de la reserva.'
      );

      return;

    }

    this.ejecutarOperacion(

      this.solicitudesService.solicitarCambio(

        solicitud.idSolicitud,

        datos.nuevaFecha,

        datos.nuevaHoraInicio,

        datos.nuevaHoraFin,

        this.userRole

      ),

      'Cambio solicitado correctamente. Pendiente de revisión del encargado.',

      'No se pudo solicitar el cambio de horario.'

    );

  }

  // RF08 y RF09: Resolver cambios pendientes.
  puedeResolverCambio(solicitud: Solicitud): boolean {

    return this.esAdministrador &&
      !!solicitud.idSolicitud &&
      solicitud.estado === 'Aprobada' &&
      !!solicitud.cambioPendiente &&
      solicitud.cambioPendiente.estado === 'pendiente';

  }

  abrirDecisionCambio(
    solicitud: Solicitud,
    aprobar: boolean
  ): void {

    if (
      !this.puedeResolverCambio(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.aprobarCambio.set(aprobar);

    this.motivoDecisionCambio.set('');

    this.mostrarDecisionCambio.set(true);

  }

  cerrarDecisionCambio(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarDecisionCambio.set(false);

    this.solicitudSeleccionada.set(null);

    this.motivoDecisionCambio.set('');

    this.mensajeError.set('');

  }

  confirmarDecisionCambio(): void {

    const solicitud = this.solicitudSeleccionada();

    if (
      !solicitud?.idSolicitud ||
      !solicitud.cambioPendiente ||
      !this.puedeResolverCambio(solicitud) ||
      this.procesando()
    ) {

      return;

    }

    const aprobar = this.aprobarCambio();

    const motivo = this.motivoDecisionCambio().trim();

    if (!aprobar && !motivo) {

      this.mensajeError.set(
        'Debés indicar el motivo del rechazo del cambio.'
      );

      return;

    }

    this.ejecutarOperacion(

      this.solicitudesService.resolverCambio(

        solicitud.idSolicitud,

        solicitud.cambioPendiente.idCambio,

        aprobar,

        motivo,

        this.userRole

      ),

      aprobar
        ? 'Cambio de horario aprobado correctamente.'
        : 'Cambio de horario rechazado correctamente.',

      'No se pudo resolver el cambio de horario.'

    );

  }

  // RF11 y RF13: Consultar historial real.
  abrirHistorial(solicitud: Solicitud): void {

    if (!solicitud.idSolicitud || this.procesando()) {

      return;

    }

    this.cerrarVentanas();

    this.limpiarMensajes();

    this.solicitudSeleccionada.set(solicitud);

    this.mostrarHistorial.set(true);

    this.cargandoHistorial.set(true);

    this.errorHistorial.set('');

    this.historial.set(null);

    const consultaActual = ++this.numeroConsultaHistorial;

    this.solicitudesService.consultarHistorial(
      solicitud.idSolicitud
    ).subscribe({

      next: datos => {

        if (
          consultaActual !== this.numeroConsultaHistorial
        ) {

          return;

        }

        this.historial.set(
          datos as HistorialSolicitud
        );

        this.cargandoHistorial.set(false);

      },

      error: err => {

        if (
          consultaActual !== this.numeroConsultaHistorial
        ) {

          return;

        }

        this.cargandoHistorial.set(false);

        this.errorHistorial.set(

          err.error?.error ||
          'No se pudo consultar el historial.'

        );

      }

    });

  }

  cerrarHistorial(): void {

    this.numeroConsultaHistorial++;

    this.mostrarHistorial.set(false);

    this.cargandoHistorial.set(false);

    this.historial.set(null);

    this.errorHistorial.set('');

    this.solicitudSeleccionada.set(null);

  }

  // Formatear fechas del historial.
  formatearFechaHora(valor: string): string {

    if (!valor) {

      return 'Sin fecha';

    }

    const fecha = new Date(
      valor.replace(' ', 'T')
    );

    if (Number.isNaN(fecha.getTime())) {

      return valor;

    }

    return fecha.toLocaleString('es-SV');

  }

  // Asignar el estilo visual de cada estado.
  obtenerClaseEstado(estado: EstadoSolicitud): string {

    switch (estado) {

      case 'Pendiente de revisión':

        return 'pending';

      case 'En revisión':

        return 'review';

      case 'Aprobada':

        return 'approved';

      case 'Rechazada':

        return 'rejected';

      case 'Cancelada':

        return 'cancelled';

    }

  }

}
