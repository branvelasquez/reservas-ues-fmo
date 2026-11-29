import { Component, signal } from '@angular/core';

import { Login } from './pages/login/login';
import { AccessRequest } from './pages/access-request/access-request';
import { ConfirmAccount } from './pages/confirm-account/confirm-account';
import { Dashboard } from './pages/dashboard/dashboard';
import { RecoverPassword } from './pages/recover-password/recover-password';
import { NewPassword } from './pages/new-password/new-password';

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
  | 'role-selection'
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

  protected readonly isDark = signal(false);
  protected readonly currentView = signal<View>('login');
  protected readonly selectedRole = signal<UserRole>('administrador');
  protected readonly correoPendiente = signal('');

  toggleTheme(): void {
    this.isDark.update(value => !value);
  }

  showAccessRequest(): void {
    this.currentView.set('request');
  }

  showLogin(): void {
    this.currentView.set('login');
  }

  showConfirm(correo?: string): void {
    if (correo) this.correoPendiente.set(correo);
    this.currentView.set('confirm');
  }

  onRegisterDone(data: { correo: string }): void {
    this.correoPendiente.set(data.correo);
    this.currentView.set('confirm');
  }

  showRecoverPassword(): void {
    this.currentView.set('recover');
  }

  showNewPasswordPreview(): void {
    this.currentView.set('new-password');
  }

  openDashboardPreview(): void {
    this.currentView.set('role-selection');
  }

  onLoginSuccess(data: { idRol: number; nombreRol: string }): void {
    // Mapear idRol a UserRole de la UI
    if (data.idRol === 1) this.selectedRole.set('estudiante');
    else if (data.idRol === 2) this.selectedRole.set('docente');
    else this.selectedRole.set('administrador');
    this.currentView.set('dashboard');
  }

  selectRole(role: UserRole): void {
    this.selectedRole.set(role);
    this.currentView.set('dashboard');
  }

  closeDashboardPreview(): void {
    this.currentView.set('login');
  }
}
