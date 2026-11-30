
import { Component, inject, signal } from '@angular/core';

import { Login } from './pages/login/login';
import { AccessRequest } from './pages/access-request/access-request';
import { ConfirmAccount } from './pages/confirm-account/confirm-account';
import { Dashboard } from './pages/dashboard/dashboard';
import { RecoverPassword } from './pages/recover-password/recover-password';
import { NewPassword } from './pages/new-password/new-password';
import { AuthService } from './core/services/auth.service';

export type UserRole =
  | 'administrador'
  | 'docente'
  | 'estudiante';

type View =
  | 'login'
  | 'request'
  | 'confirm'
  | 'recover'
  | 'new-password'
  | 'dashboard';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [
    Login,
    AccessRequest,
    ConfirmAccount,
    Dashboard,
    RecoverPassword,
    NewPassword
  ],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {

  private readonly auth = inject(AuthService);

  protected readonly isDark = signal(false);
  protected readonly currentView = signal<View>('login');
  protected readonly selectedRole = signal<UserRole>('estudiante');
  protected readonly correoPendiente = signal('');

  constructor() {
    this.restaurarSesion();
  }

  // Si existe una sesión válida (token no expirado), se abre
  // directamente el panel del rol al recargar la página.
  private restaurarSesion(): void {
    const usuario = this.auth.getUsuario();

    if (!usuario || !this.auth.isLoggedIn()) {
      this.auth.logout();
      return;
    }

    this.onLoginSuccess({
      idRol: Number(usuario.idRol),
      nombreRol: usuario.nombreRol
    });
  }

  // Cambiar entre tema claro y oscuro.
  toggleTheme(): void {
    this.isDark.update(value => !value);
  }

  // Mostrar formulario de registro.
  showAccessRequest(): void {
    this.currentView.set('request');
  }

  // Regresar al inicio de sesión.
  showLogin(): void {
    this.currentView.set('login');
  }

  // Mostrar la confirmación del correo.
  showConfirm(correo?: string): void {
    if (correo) {
      this.correoPendiente.set(correo);
    }

    this.currentView.set('confirm');
  }

  // Continuar después del registro.
  onRegisterDone(data: { correo: string }): void {
    this.correoPendiente.set(data.correo);
    this.currentView.set('confirm');
  }

  // Mostrar recuperación de contraseña.
  showRecoverPassword(): void {
    this.currentView.set('recover');
  }

  // Mostrar formulario de nueva contraseña.
  showNewPasswordPreview(): void {
    this.currentView.set('new-password');
  }

  // Asignar el panel según el rol recibido de la API.
  onLoginSuccess(data: { idRol: number; nombreRol: string }): void {

    if (!this.auth.getToken()) {
      this.auth.logout();
      this.showLogin();
      return;
    }

    if (data.idRol === 1) {
      this.selectedRole.set('estudiante');
    }
    else if (data.idRol === 2) {
      this.selectedRole.set('docente');
    }
    else if (data.idRol === 3) {
      this.selectedRole.set('administrador');
    }
    else {
      this.auth.logout();
      this.showLogin();
      return;
    }

    this.currentView.set('dashboard');
  }

  // Cerrar sesión y eliminar las credenciales almacenadas.
  closeDashboardPreview(): void {
    this.auth.logout();
    this.correoPendiente.set('');
    this.selectedRole.set('estudiante');
    this.currentView.set('login');
  }
}
