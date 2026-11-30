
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
  @Output() forgotPassword = new EventEmitter<void>();
  @Output() loginSuccess = new EventEmitter<{
    idRol: number;
    nombreRol: string;
  }>();

  protected readonly showPassword = signal(false);
  protected readonly message = signal('');
  protected readonly error = signal('');
  protected readonly loading = signal(false);

  protected correo = '';
  protected contrasenia = '';

  // Mostrar u ocultar la contraseña.
  togglePassword(): void {
    this.showPassword.update(value => !value);
  }

  // Iniciar sesión mediante la API.
  onLogin(event: Event): void {

    event.preventDefault();

    if (this.loading()) {
      return;
    }

    this.message.set('');
    this.error.set('');

    if (!this.correo.trim() || !this.contrasenia) {
      this.error.set('Correo y contraseña son obligatorios.');
      return;
    }

    this.loading.set(true);

    this.auth.login(
      this.correo.trim(),
      this.contrasenia
    ).subscribe({

      next: (res) => {

        this.loading.set(false);

        const idRol = res.user.idRol;

        // Validar que el usuario tenga un rol permitido.
        if (idRol !== 1 && idRol !== 2 && idRol !== 3) {
          this.auth.logout();
          this.error.set('El usuario no tiene un rol autorizado.');
          return;
        }

        if (!res.token) {
          this.auth.logout();
          this.error.set('No se pudo establecer una sesión válida.');
          return;
        }

        this.contrasenia = '';

        this.message.set('Inicio de sesión correcto.');

        // Enviar el rol real del usuario autenticado.
        this.loginSuccess.emit({
          idRol: res.user.idRol,
          nombreRol: res.user.nombreRol
        });
      },

      error: (err) => {

        this.loading.set(false);
        this.auth.logout();

        if (err.status === 0) {
          this.error.set(
            'No se pudo conectar con el servidor. Intentá nuevamente.'
          );
        }
        else {
          const msg = err?.error?.error ||
            'Correo o contraseña incorrectos, o la cuenta aún no está activada.';

          this.error.set(msg);
        }
      }
    });
  }

  // Abrir el formulario de registro.
  showAccessRequest(): void {
    this.requestAccess.emit();
  }

  // Abrir la recuperación de contraseña.
  openForgotPassword(): void {
    this.forgotPassword.emit();
  }
}
