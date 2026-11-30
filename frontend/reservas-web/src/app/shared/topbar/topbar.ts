
import {
  Component,
  EventEmitter,
  Input,
  Output,
  inject
} from '@angular/core';

import {
  AuthService,
  LoginResponse
} from '../../core/services/auth.service';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [],
  templateUrl: './topbar.html',
  styleUrl: './topbar.css'
})
export class Topbar {

  private readonly auth = inject(AuthService);

  @Input() activeModule = 'Inicio';

  @Input() isDark = false;

  @Output() toggleTheme = new EventEmitter<void>();

  // Obtener los datos del usuario autenticado.
  get usuario(): LoginResponse['user'] | null {

    if (!this.auth.isLoggedIn()) {
      return null;
    }

    const datos = localStorage.getItem('user');

    if (!datos) {
      return null;
    }

    try {
      return JSON.parse(datos);
    }
    catch {
      return null;
    }
  }

  // Mostrar el nombre real del usuario.
  get nombreUsuario(): string {
    return this.usuario?.nombreUsuario || 'Usuario';
  }

  // Mostrar el correo institucional.
  get correoUsuario(): string {
    return this.usuario?.correoUsuario || '';
  }

  // Identificar el rol del usuario.
  get nombreRol(): string {

    const idRol = this.usuario?.idRol;

    if (idRol === 1) {
      return 'Estudiante';
    }
    else if (idRol === 2) {
      return 'Docente';
    }
    else if (idRol === 3) {
      return 'Encargado';
    }
    else {
      return 'Sin rol autorizado';
    }
  }

  // Obtener las iniciales para el avatar.
  get iniciales(): string {

    const nombre = this.nombreUsuario.trim();

    return nombre
      .split(/\s+/)
      .slice(0, 2)
      .map(palabra => palabra.charAt(0))
      .join('')
      .toUpperCase();
  }

  // Cambiar el tema de la plataforma.
  changeTheme(): void {
    this.toggleTheme.emit();
  }
}
