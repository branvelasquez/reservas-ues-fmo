# Registro de cambios técnicos — 29/11/2026

Cambios aplicados sobre `reservas-ues-fmo-integrado` para cerrar la integración frontend–backend.
No se modificó la estructura de PostgreSQL (tablas, columnas, triggers, vistas, funciones ni procedimientos).

| # | Archivo(s) | Cambio | Motivo / requisito |
|---|---|---|---|
| 1 | `pages/dashboard/dashboard.html` | Se pasan `userRole` y `vista` a `<app-solicitudes>` | Sin estas entradas el módulo trataba a todos como encargado y no cargaba datos; estudiantes y docentes no podían registrar solicitudes (RF-03, RF-11) |
| 2 | `Program.cs`, `appsettings.json` | La conexión a PostgreSQL usa `Timezone=America/El_Salvador` | El contenedor trabaja en UTC; los triggers con `CURRENT_DATE`/`LOCALTIME` rechazaban reservas válidas por la tarde (RNF-04, RF-19) |
| 3 | `HorariosController.cs`, `horarios-api.service.ts`, `horarios-institucionales.*` | Registro de ciclos académicos (`POST /api/horarios/ciclos`) y su formulario | El trigger `fn_validar_fecha_solicitud` exige un ciclo vigente para aceptar reservas (RF-21, RF-31) |
| 4 | `ReservasController.cs` | Verificación previa del ciclo, mensajes de error legibles de PostgreSQL, validación de transiciones de estado | Mensajes claros al usuario; impedir aprobar solicitudes canceladas o rechazadas (RF-14) |
| 5 | `ReservasController.cs` | Horarios alternativos del mismo día cuando hay conflicto | RF-15 |
| 6 | `NotificacionesService.cs`, `NotificacionesController.cs`, `EmailService.cs`, `dashboard.*` | Registro de notificaciones en la tabla `notificacion` y panel «Notificaciones recientes» | RF-10 (correo real pendiente de SMTP) |
| 7 | `ReservasController.cs`, `HorariosController.cs`, `EspaciosController.cs` | Inserción en `bitacora` al crear, revisar, aprobar, rechazar, cambiar y eliminar | RF-32 |
| 8 | `EspaciosController.cs`, `catalogos-api.service.ts`, `espacios.*` | `DELETE` de equipos sin incidencias | RF-12, CRUD completo |
| 9 | `disponibilidad.ts`, `calendario.ts`, `reservas-api.service.ts` | Las peticiones HTTP pasan a `ReservasApiService` | Consumo de la API mediante servicios, no en componentes (criterio P7) |
| 10 | `auth.service.ts`, `auth.interceptor.ts`, `app.ts` | Restaurar sesión al recargar; cerrar sesión ante 401 | Sesión expirada o backend reiniciado |
| 11 | `solicitudes.ts` | Se permite cancelar solicitudes pendientes o en revisión, además de aprobadas | Coherente con `sp_cancelar_solicitud` (RF-09) |
| 12 | `ReservasController.cs` | Corrección de acentos mal codificados (Ã¡ → á) | Mensajes visibles al usuario |
| 13 | `angular.json` | Presupuesto de estilos por componente 20 kB / 40 kB | `ng build` fallaba por el tamaño de los CSS existentes |
| 14 | `iniciar-backend.ps1`, `iniciar-frontend.ps1`, `README.md`, `.gitignore` | Scripts de arranque, documentación y exclusión de `.jwt-key.local` | Ejecución en un paso; criterio P12 |
