import { Component, EventEmitter, Output, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login {
  private readonly auth = inject(AuthService);

  @Output() requestAccess = new EventEmitter<void>();
  @Output() previewDashboard = new EventEmitter<void>();
  @Output() forgotPassword = new EventEmitter<void>();
  @Output() loginSuccess = new EventEmitter<{ idRol: number; nombreRol: string }>();

  protected readonly showPassword = signal(false);
  protected readonly message = signal('');
  protected readonly error = signal('');
  protected readonly loading = signal(false);

  protected correo = '';
  protected contrasenia = '';

  togglePassword(): void {
    this.showPassword.update(value => !value);
  }

  onLogin(event: Event): void {
    event.preventDefault();
    this.message.set('');
    this.error.set('');

    if (!this.correo.trim() || !this.contrasenia) {
      this.error.set('Correo y contraseña son obligatorios.');
      return;
    }

    this.loading.set(true);

    this.auth.login(this.correo.trim(), this.contrasenia).subscribe({
      next: (res) => {
        this.loading.set(false);
        this.message.set('Inicio de sesión correcto.');
        this.loginSuccess.emit({
          idRol: res.user.idRol,
          nombreRol: res.user.nombreRol
        });
      },
      error: (err) => {
        this.loading.set(false);
        const msg =
          err?.error?.error ||
          'Correo o contraseña incorrectos, o la cuenta aún no está confirmada/activada.';
        this.error.set(msg);
        console.error('Error login:', err);
      }
    });
  }

  showAccessRequest(): void {
    this.requestAccess.emit();
  }

  openForgotPassword(): void {
    this.forgotPassword.emit();
  }

  openDashboardPreview(): void {
    this.previewDashboard.emit();
  }
}
