import { Component, EventEmitter, OnInit, Output, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService, AreaDto, CarreraDto } from '../../core/services/auth.service';

@Component({
  selector: 'app-access-request',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './access-request.html',
  styleUrl: './access-request.css'
})
export class AccessRequest implements OnInit {
  private readonly auth = inject(AuthService);

  @Output() backToLogin = new EventEmitter<void>();
  @Output() goToConfirm = new EventEmitter<{ correo: string }>();

  protected readonly message = signal('');
  protected readonly error = signal('');
  protected readonly loading = signal(false);
  protected readonly cargandoCatalogos = signal(true);

  protected nombre = '';
  protected correo = '';
  protected idRol: number = 1;
  protected idCarrera: number | null = null;
  protected idArea: number | null = null;

  protected carreras: CarreraDto[] = [];
  protected areas: AreaDto[] = [];

  ngOnInit(): void {
    this.auth.health().subscribe({
      next: (h) => {
        if (!h.ok || h.carreras === 0) {
          this.error.set(
            'La base de datos no tiene carreras cargadas. Abrí http://localhost:5092/api/catalogos/health y revisá el seed SQL.'
          );
        }
      },
      error: () => {
        this.error.set(
          'No se pudo conectar al API (http://localhost:5092). ¿Está corriendo el backend?'
        );
      }
    });

    this.auth.getCarreras().subscribe({
      next: (list) => {
        this.carreras = list;
        if (list.length > 0) this.idCarrera = list[0].idCarrera;
        this.cargandoCatalogos.set(false);
      },
      error: () => {
        this.cargandoCatalogos.set(false);
        this.error.set('No se pudieron cargar las carreras desde el API.');
      }
    });

    this.auth.getAreas().subscribe({
      next: (list) => {
        this.areas = list;
        if (list.length > 0 && this.idRol === 2) this.idArea = list[0].idArea;
      }
    });
  }

  onRolChange(): void {
    if (this.idRol === 1) {
      this.idArea = null;
      if (this.carreras.length > 0) this.idCarrera = this.carreras[0].idCarrera;
    } else {
      this.idCarrera = null;
      if (this.areas.length > 0) this.idArea = this.areas[0].idArea;
    }
  }

  onRequestAccess(event: Event): void {
    event.preventDefault();
    this.message.set('');
    this.error.set('');

    if (!this.nombre.trim() || !this.correo.trim()) {
      this.error.set('Nombre y correo son obligatorios.');
      return;
    }

    const correoNorm = this.correo.trim().toLowerCase();
    if (!correoNorm.endsWith('@ues.edu.sv')) {
      this.error.set('Debe utilizar un correo institucional (@ues.edu.sv).');
      return;
    }

    if (this.idRol === 1 && !this.idCarrera) {
      this.error.set('Seleccioná una carrera.');
      return;
    }
    if (this.idRol === 2 && !this.idArea) {
      this.error.set('Seleccioná un área académica.');
      return;
    }

    this.loading.set(true);

    this.auth
      .register({
        nombreUsuario: this.nombre.trim(),
        correoUsuario: this.correo.trim(),
        idRol: Number(this.idRol),
        idCarrera: this.idRol === 1 ? Number(this.idCarrera) : null,
        idArea: this.idRol === 2 ? Number(this.idArea) : null
      })
      .subscribe({
        next: (res) => {
          this.loading.set(false);
          this.message.set(
            res.message ||
              'Cuenta creada. Revisá la CONSOLA DEL BACKEND para el código de 6 dígitos.'
          );
          this.goToConfirm.emit({ correo: this.correo.trim() });
        },
        error: (err) => {
          this.loading.set(false);
          const msg =
            err?.error?.error ||
            err?.error?.title ||
            err?.message ||
            'No se pudo enviar la solicitud.';
          this.error.set(typeof msg === 'string' ? msg : JSON.stringify(msg));
          console.error('Error registro:', err);
        }
      });
  }

  showLogin(): void {
    this.backToLogin.emit();
  }
}
