
import {
  Component,
  computed,
  signal,
  inject,
  OnInit
} from '@angular/core';

import { FormsModule } from '@angular/forms';

import { Observable, forkJoin } from 'rxjs';

import {
  CatalogosApiService,
  EspacioApi
} from '../../core/services/catalogos-api.service';

import {
  HorariosApiService,
  HorarioApi,
  CicloApi,
  CrearHorario,
  ActualizarHorario,
  CrearCiclo
} from '../../core/services/horarios-api.service';

import {
  AuthService
} from '../../core/services/auth.service';

interface DiaInstitucional {

  id: number;
  nombre: string;
  codigo: string;

}

interface FormularioHorario {

  asignatura: string;
  docente: string;
  dias: number[];
  horaInicio: string;
  horaFin: string;
  idCiclo: number;

}

@Component({
  selector: 'app-horarios-institucionales',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './horarios-institucionales.html',
  styleUrl: './horarios-institucionales.css'
})
export class HorariosInstitucionales implements OnInit {

  private readonly api = inject(HorariosApiService);

  private readonly catalogos = inject(CatalogosApiService);

  private readonly auth = inject(AuthService);

  protected readonly espacios = signal<EspacioApi[]>([]);

  protected readonly ciclos = signal<CicloApi[]>([]);

  protected readonly horarios = signal<HorarioApi[]>([]);

  protected readonly cargando = signal(false);

  protected readonly procesando = signal(false);

  protected readonly errorConsulta = signal('');

  protected readonly mensajeValidacion = signal('');

  protected readonly tipoMensaje =
    signal<'error' | 'exito'>('error');

  protected readonly espacioSeleccionado =
    signal<EspacioApi | null>(null);

  protected readonly horarioSeleccionado =
    signal<HorarioApi | null>(null);

  protected readonly mostrarFormularioHorario =
    signal(false);

  protected readonly cicloFiltro = signal(0);

  // RF21: registro de ciclos académicos.
  protected readonly mostrarFormularioCiclo = signal(false);

  protected nuevoCiclo: CrearCiclo = {
    nombre: '',
    fechaInicio: '',
    fechaFin: ''
  };

  private numeroConsulta = 0;

  protected readonly dias: DiaInstitucional[] = [

    { id: 1, nombre: 'Lunes', codigo: 'lunes' },

    { id: 2, nombre: 'Martes', codigo: 'martes' },

    { id: 3, nombre: 'Miércoles', codigo: 'miercoles' },

    { id: 4, nombre: 'Jueves', codigo: 'jueves' },

    { id: 5, nombre: 'Viernes', codigo: 'viernes' },

    { id: 6, nombre: 'Sábado', codigo: 'sabado' }

  ];

  protected nuevoHorario: FormularioHorario = {

    asignatura: '',
    docente: '',
    dias: [],
    horaInicio: '',
    horaFin: '',
    idCiclo: 0

  };

  // Obtener el rol para controlar los botones visibles.
  // El backend comprueba nuevamente los permisos.
  protected get esEncargado(): boolean {

    const token = this.auth.getToken();

    if (!token) {

      return false;

    }

    try {

      const parte = token.split('.')[1];

      const base64 = parte
        .replace(/-/g, '+')
        .replace(/_/g, '/');

      const datos = JSON.parse(atob(base64));

      const rol =
        datos.role ??
        datos['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];

      return Number(rol) === 3;

    } catch {

      return false;

    }

  }

  // Total de espacios autorizados.
  protected readonly totalEspacios = computed(() => {

    return this.espacios().length;

  });

  // Total de horarios registrados.
  protected readonly totalHorarios = computed(() => {

    return this.horarios().length;

  });

  // Total de ciclos académicos.
  protected readonly totalCiclos = computed(() => {

    return this.ciclos().length;

  });

  // Horarios correspondientes al espacio seleccionado.
  protected readonly horariosDelEspacio = computed(() => {

    const espacio = this.espacioSeleccionado();

    const ciclo = this.cicloFiltro();

    if (!espacio) {

      return [];

    }

    return this.horarios()
      .filter(horario => {

        const mismoEspacio =
          horario.id_espacio === espacio.id_espacio;

        const mismoCiclo =
          ciclo === 0 || horario.id_ciclo === ciclo;

        return mismoEspacio && mismoCiclo;

      })
      .sort((a, b) => {

        const ordenA = this.dias.findIndex(
          dia => dia.codigo === a.dia_semana
        );

        const ordenB = this.dias.findIndex(
          dia => dia.codigo === b.dia_semana
        );

        if (ordenA !== ordenB) {

          return ordenA - ordenB;

        }

        return a.hora_inicio.localeCompare(
          b.hora_inicio
        );

      });

  });

  // Ciclos que todavía no han finalizado.
  protected readonly ciclosDisponibles = computed(() => {

    const hoy = this.obtenerFechaActual();

    return this.ciclos().filter(
      ciclo => ciclo.fecha_fin >= hoy
    );

  });

  ngOnInit(): void {

    this.cargarDatos();

  }

  // Consultar simultáneamente los catálogos y horarios.
  protected cargarDatos(): void {

    const consulta = ++this.numeroConsulta;

    this.cargando.set(true);

    this.errorConsulta.set('');

    forkJoin({

      espacios: this.catalogos.obtenerEspacios(),

      ciclos: this.api.obtenerCiclos(),

      horarios: this.api.obtenerHorarios()

    }).subscribe({

      next: datos => {

        if (consulta !== this.numeroConsulta) {

          return;

        }

        this.espacios.set(datos.espacios);

        this.ciclos.set(datos.ciclos);

        this.horarios.set(datos.horarios);

        const seleccionado = this.espacioSeleccionado();

        if (seleccionado) {

          const actualizado = datos.espacios.find(
            espacio =>
              espacio.id_espacio === seleccionado.id_espacio
          );

          this.espacioSeleccionado.set(
            actualizado ?? null
          );

        }

        this.cargando.set(false);

      },

      error: err => {

        if (consulta !== this.numeroConsulta) {

          return;

        }

        this.espacios.set([]);

        this.ciclos.set([]);

        this.horarios.set([]);

        this.espacioSeleccionado.set(null);

        this.cargando.set(false);

        this.errorConsulta.set(

          err.error?.error ||
          'No fue posible consultar los horarios institucionales.'

        );

      }

    });

  }

  protected actualizarDatos(): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensaje();

    this.cargarDatos();

  }

  // Contar horarios registrados por espacio.
  protected horariosPorEspacio(
    idEspacio: number
  ): number {

    return this.horarios().filter(

      horario => horario.id_espacio === idEspacio

    ).length;

  }

  protected abrirEspacio(
    espacio: EspacioApi
  ): void {

    if (this.procesando()) {

      return;

    }

    this.espacioSeleccionado.set(espacio);

    this.cicloFiltro.set(0);

    this.cerrarFormularioHorario();

    this.limpiarMensaje();

  }

  protected volverAlCatalogo(): void {

    if (this.procesando()) {

      return;

    }

    this.espacioSeleccionado.set(null);

    this.cicloFiltro.set(0);

    this.cerrarFormularioHorario();

    this.limpiarMensaje();

  }

  protected actualizarFiltroCiclo(
    valor: string
  ): void {

    this.cicloFiltro.set(Number(valor) || 0);

  }

  // Verificar si el espacio admite modificaciones.
  protected puedeRegistrar(): boolean {

    const espacio = this.espacioSeleccionado();

    return this.esEncargado &&
      espacio !== null &&
      espacio.activo &&
      this.ciclosDisponibles().length > 0;

  }

  // No modificar horarios de ciclos finalizados.
  protected puedeEditar(
    horario: HorarioApi
  ): boolean {

    const espacio = this.espacioSeleccionado();

    const ciclo = this.ciclos().find(

      item => item.id_ciclo === horario.id_ciclo

    );

    return this.esEncargado &&
      espacio !== null &&
      espacio.activo &&
      espacio.id_espacio === horario.id_espacio &&
      ciclo !== undefined &&
      ciclo.fecha_fin >= this.obtenerFechaActual();

  }

  // Abrir formulario para registrar horarios.
  protected abrirFormularioHorario(): void {

    if (!this.puedeRegistrar() || this.procesando()) {

      return;

    }

    const ciclos = this.ciclosDisponibles();

    const hoy = this.obtenerFechaActual();

    const cicloSeleccionado = ciclos.find(

      ciclo => ciclo.id_ciclo === this.cicloFiltro()

    );

    const cicloActual = ciclos.find(

      ciclo =>
        ciclo.fecha_inicio <= hoy &&
        ciclo.fecha_fin >= hoy

    );

    this.horarioSeleccionado.set(null);

    this.nuevoHorario = {

      asignatura: '',

      docente: '',

      dias: [],

      horaInicio: '',

      horaFin: '',

      idCiclo:
        cicloSeleccionado?.id_ciclo ??
        cicloActual?.id_ciclo ??
        ciclos[0]?.id_ciclo ??
        0

    };

    this.limpiarMensaje();

    this.mostrarFormularioHorario.set(true);

  }

  // Abrir formulario para modificar un horario.
  protected abrirEdicionHorario(
    horario: HorarioApi
  ): void {

    if (!this.puedeEditar(horario) || this.procesando()) {

      return;

    }

    const dia = this.dias.find(

      item => item.codigo === horario.dia_semana

    );

    if (!dia) {

      this.mostrarMensaje(
        'El día del horario no es válido.',
        'error'
      );

      return;

    }

    this.horarioSeleccionado.set(horario);

    this.nuevoHorario = {

      asignatura: horario.asignatura,

      docente: horario.docente_titular,

      dias: [dia.id],

      horaInicio: horario.hora_inicio.substring(0, 5),

      horaFin: horario.hora_fin.substring(0, 5),

      idCiclo: horario.id_ciclo

    };

    this.limpiarMensaje();

    this.mostrarFormularioHorario.set(true);

  }

  protected cerrarFormularioHorario(): void {

    if (this.procesando()) {

      return;

    }

    this.mostrarFormularioHorario.set(false);

    this.horarioSeleccionado.set(null);

    this.limpiarMensaje();

  }

  // Seleccionar uno o varios días.
  protected seleccionarDia(
    idDia: number,
    seleccionado: boolean
  ): void {

    if (this.procesando()) {

      return;

    }

    if (!this.dias.some(dia => dia.id === idDia)) {

      return;

    }

    // Al editar solo se permite un día.
    if (this.horarioSeleccionado()) {

      if (seleccionado) {

        this.nuevoHorario.dias = [idDia];

      }

      return;

    }

    if (seleccionado) {

      if (!this.nuevoHorario.dias.includes(idDia)) {

        this.nuevoHorario.dias = [

          ...this.nuevoHorario.dias,

          idDia

        ];

      }

    } else {

      this.nuevoHorario.dias =
        this.nuevoHorario.dias.filter(

          dia => dia !== idDia

        );

    }

  }

  protected diaSeleccionado(
    idDia: number
  ): boolean {

    return this.nuevoHorario.dias.includes(idDia);

  }

  // Validar que el horario respete la jornada.
  private validarHorarioInstitucional(
    inicio: string,
    fin: string
  ): boolean {

    const formato = /^([01]\d|2[0-3]):[0-5]\d$/;

    if (!formato.test(inicio) || !formato.test(fin)) {

      return false;

    }

    if (fin <= inicio) {

      return false;

    }

    const manana =

      inicio >= '07:00' &&

      fin <= '12:00';

    const tarde =

      inicio >= '13:00' &&

      fin <= '16:00';

    return manana || tarde;

  }

  // Registrar o modificar según el formulario abierto.
  protected guardarHorario(): void {

    if (this.procesando()) {

      return;

    }

    this.limpiarMensaje();

    const espacio = this.espacioSeleccionado();

    const horario = this.horarioSeleccionado();

    const datos = this.nuevoHorario;

    if (!espacio || !this.esEncargado) {

      return;

    }

    if (horario) {

      if (!this.puedeEditar(horario)) {

        return;

      }

    } else {

      if (!this.puedeRegistrar()) {

        return;

      }

    }

    const asignatura = datos.asignatura.trim();

    const docente = datos.docente.trim();

    if (!asignatura || !docente) {

      this.mostrarMensaje(

        'La asignatura y el docente titular son obligatorios.',

        'error'

      );

      return;

    }

    if (asignatura.length > 120) {

      this.mostrarMensaje(

        'La asignatura no puede superar los 120 caracteres.',

        'error'

      );

      return;

    }

    if (docente.length > 100) {

      this.mostrarMensaje(

        'El docente no puede superar los 100 caracteres.',

        'error'

      );

      return;

    }

    if (datos.dias.length === 0) {

      this.mostrarMensaje(

        'Selecciona al menos un día.',

        'error'

      );

      return;

    }

    if (datos.dias.some(

      id => !this.dias.some(dia => dia.id === id)

    )) {

      this.mostrarMensaje(

        'Uno de los días seleccionados no es válido.',

        'error'

      );

      return;

    }

    if (!this.validarHorarioInstitucional(

      datos.horaInicio,

      datos.horaFin

    )) {

      this.mostrarMensaje(

        'El horario debe estar entre 07:00 y 12:00 o entre 13:00 y 16:00. La hora final debe ser mayor que la inicial.',

        'error'

      );

      return;

    }

    const idCiclo = horario

      ? horario.id_ciclo

      : Number(datos.idCiclo);

    const cicloValido = this.ciclosDisponibles().some(

      ciclo => ciclo.id_ciclo === idCiclo

    );

    if (!cicloValido) {

      this.mostrarMensaje(

        'Selecciona un ciclo académico válido que no haya finalizado.',

        'error'

      );

      return;

    }

    let operacion: Observable<unknown>;

    if (horario) {

      if (datos.dias.length !== 1) {

        this.mostrarMensaje(

          'Solo puedes seleccionar un día al modificar un horario.',

          'error'

        );

        return;

      }

      const solicitud: ActualizarHorario = {

        asignatura: asignatura,

        docenteTitular: docente,

        horaInicio: datos.horaInicio,

        horaFin: datos.horaFin,

        dia: datos.dias[0]

      };

      operacion = this.api.actualizarHorario(

        horario.id_horario,

        solicitud

      );

    } else {

      const solicitud: CrearHorario = {

        idEspacio: espacio.id_espacio,

        asignatura: asignatura,

        docenteTitular: docente,

        idCiclo: idCiclo,

        horaInicio: datos.horaInicio,

        horaFin: datos.horaFin,

        dias: datos.dias

      };

      operacion = this.api.registrarHorario(

        solicitud

      );

    }

    this.procesando.set(true);

    operacion.subscribe({

      next: () => {

        this.procesando.set(false);

        this.mostrarFormularioHorario.set(false);

        this.horarioSeleccionado.set(null);

        this.mostrarMensaje(

          horario

            ? 'Horario actualizado correctamente.'

            : 'Horarios registrados correctamente.',

          'exito'

        );

        this.cargarDatos();

      },

      error: err => {

        this.procesando.set(false);

        this.mostrarMensaje(

          err.error?.error ||

          (err.status === 403

            ? 'No tienes permisos para realizar esta operación.'

            : 'No fue posible guardar el horario institucional.'),

          'error'

        );

      }

    });

  }

  // Mostrar el tipo de espacio.
  protected obtenerTipoEspacio(
    tipo: string
  ): string {

    if (tipo === 'laboratorio') {

      return 'Laboratorio';

    }

    if (tipo === 'aula_computo') {

      return 'Aula de cómputo';

    }

    return tipo;

  }

  // Mostrar el nombre del día.
  protected obtenerDiaVisible(
    codigo: string
  ): string {

    return this.dias.find(

      dia => dia.codigo === codigo

    )?.nombre ?? codigo;

  }

  // Mostrar el ciclo académico.
  protected obtenerPeriodo(
    horario: HorarioApi
  ): string {

    return horario.nombre_ciclo ??

      this.ciclos().find(

        ciclo => ciclo.id_ciclo === horario.id_ciclo

      )?.nombre_ciclo ??

      'Ciclo ' + horario.id_ciclo;

  }

  protected obtenerEstadoCiclo(
    idCiclo: number
  ): string {

    const ciclo = this.ciclos().find(

      item => item.id_ciclo === idCiclo

    );

    if (!ciclo) {

      return 'No identificado';

    }

    const hoy = this.obtenerFechaActual();

    if (ciclo.fecha_fin < hoy) {

      return 'Finalizado';

    }

    if (ciclo.fecha_inicio > hoy) {

      return 'Próximo';

    }

    return 'Vigente';

  }

  protected formatearHora(
    hora: string
  ): string {

    return hora.substring(0, 5);

  }

  private obtenerFechaActual(): string {

    const fecha = new Date();

    const anio = fecha.getFullYear();

    const mes = String(

      fecha.getMonth() + 1

    ).padStart(2, '0');

    const dia = String(

      fecha.getDate()

    ).padStart(2, '0');

    return `${anio}-${mes}-${dia}`;

  }

  // RF21: abrir o cerrar el formulario de ciclos académicos.
  protected alternarFormularioCiclo(): void {

    if (this.procesando()) {
      return;
    }

    this.limpiarMensaje();

    this.nuevoCiclo = {
      nombre: '',
      fechaInicio: '',
      fechaFin: ''
    };

    this.mostrarFormularioCiclo.update(valor => !valor);

  }

  // RF21: registrar un ciclo académico mediante la API.
  protected guardarCiclo(): void {

    if (this.procesando() || !this.esEncargado) {
      return;
    }

    const datos: CrearCiclo = {
      nombre: this.nuevoCiclo.nombre.trim(),
      fechaInicio: this.nuevoCiclo.fechaInicio,
      fechaFin: this.nuevoCiclo.fechaFin
    };

    if (!datos.nombre || !datos.fechaInicio || !datos.fechaFin) {
      this.mostrarMensaje('Completá el nombre y las fechas del ciclo.', 'error');
      return;
    }

    if (datos.fechaFin <= datos.fechaInicio) {
      this.mostrarMensaje(
        'La fecha de finalización debe ser posterior a la fecha de inicio.',
        'error'
      );
      return;
    }

    this.procesando.set(true);
    this.limpiarMensaje();

    this.api.registrarCiclo(datos).subscribe({

      next: respuesta => {
        this.procesando.set(false);
        this.mostrarFormularioCiclo.set(false);
        this.mostrarMensaje(
          respuesta.mensaje || 'Ciclo académico registrado correctamente.',
          'exito'
        );
        this.cargarDatos();
      },

      error: err => {
        this.procesando.set(false);
        this.mostrarMensaje(
          err.error?.error ||
          (err.status === 403
            ? 'No tienes permisos para registrar ciclos.'
            : 'No fue posible registrar el ciclo académico.'),
          'error'
        );
      }

    });

  }

  protected mostrarMensaje(
    mensaje: string,
    tipo: 'error' | 'exito'
  ): void {

    this.mensajeValidacion.set(mensaje);

    this.tipoMensaje.set(tipo);

  }

  protected limpiarMensaje(): void {

    this.mensajeValidacion.set('');

  }

}
