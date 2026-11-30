import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

// RF10: notificación registrada en PostgreSQL (tabla notificacion).
export interface NotificacionApi {

  id_notificacion: number;
  id_solicitud: number | null;
  tipo: string;
  asunto: string;
  fecha_envio: string;
  estado_envio: string;

}

@Injectable({
  providedIn: 'root'
})
export class NotificacionesApiService {

  private readonly http = inject(HttpClient);

  private readonly url = `${environment.apiUrl}/notificaciones`;

  // Consultar las notificaciones del usuario autenticado.
  obtenerNotificaciones(limite: number = 10): Observable<NotificacionApi[]> {

    const params = new HttpParams().set('limite', limite);

    return this.http.get<NotificacionApi[]>(this.url, { params });

  }

}
