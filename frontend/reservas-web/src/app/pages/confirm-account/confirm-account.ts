import { Component, EventEmitter, Input, Output, inject, signal, OnChanges } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-confirm-account',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './confirm-account.html',
  styleUrl: './confirm-account.css'
})
export class ConfirmAccount implements OnChanges {
  private readonly auth = inject(AuthService);

  @Input() correoInicial = '';
  @Output() backToLogin = new EventEmitter<void>();
  @Output() accountReady = new EventEmitter<void>();

  protected correo = '';
  protected codigo = '';
  protected contrasenia = '';
  protected confirmar = '';

  protected readonly step = signal<'codigo' | 'password'>('codigo');
  protected readonly message = signal('');
  protected readonly error = signal('');
  protected readonly loading = signal(false);
  protected readonly showPassword = signal(false);

  ngOnChanges(): void {
    if (this.correoInicial) {
      this.correo = this.correoInicial;
    }
  }

  togglePassword(): void {
    this.showPassword.update(v => !v);
  }

  onConfirmarCodigo(event: Event): void {
    event.preventDefault();
    this.error.set('');
    this.message.set('');

    if (!this.correo.trim() || !this.codigo.trim()) {
      this.error.set('Correo y código son obligatorios.');
      return;
    }

    this.loading.set(true);
    this.auth.confirmarCorreo(this.correo.trim(), this.codigo.trim()).subscribe({
      next: (res) => {
        this.loading.set(false);
        this.message.set(res.message || 'Correo confirmado. Ahora creá tu contraseña.');
        this.step.set('password');
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(err?.error?.error || 'Código inválido o expirado.');
      }
    });
  }

  onEstablecerContrasena(event: Event): void {
    event.preventDefault();
    this.error.set('');
    this.message.set('');

    if (this.contrasenia.length < 8) {
      this.error.set('La contraseña debe tener al menos 8 caracteres.');
      return;
    }
    if (this.contrasenia !== this.confirmar) {
      this.error.set('Las contraseñas no coinciden.');
      return;
    }

    this.loading.set(true);
    this.auth
      .establecerContrasena(this.correo.trim(), this.codigo.trim(), this.contrasenia)
      .subscribe({
        next: (res) => {
          this.loading.set(false);
          this.message.set(res.message || 'Contraseña establecida. Ya podés iniciar sesión.');
          setTimeout(() => this.accountReady.emit(), 1200);
        },
        error: (err) => {
          this.loading.set(false);
          this.error.set(err?.error?.error || 'No se pudo establecer la contraseña.');
        }
      });
  }

  reenviar(): void {
    this.error.set('');
    this.message.set('');
    if (!this.correo.trim()) {
      this.error.set('Ingresá el correo para reenviar el código.');
      return;
    }
    this.loading.set(true);
    this.auth.reenviarCodigo(this.correo.trim()).subscribe({
      next: (res) => {
        this.loading.set(false);
        this.message.set(res.message || 'Código reenviado. Revisá la consola del backend.');
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(err?.error?.error || 'No se pudo reenviar el código.');
      }
    });
  }

  showLogin(): void {
    this.backToLogin.emit();
  }
}
