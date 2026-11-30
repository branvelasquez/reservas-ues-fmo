# Sistema de Reserva de Laboratorios y Aulas de Cómputo — UES FMO

Proyecto integrador de **Programación para Internet (PPI)**, **Base de Datos II (BD2)** e
**Ingeniería de Requerimientos (INR)** — Universidad de El Salvador, Facultad Multidisciplinaria Oriental.

Permite a estudiantes y docentes solicitar laboratorios y aulas de cómputo, y a los encargados
revisar, aprobar o rechazar esas solicitudes, administrar espacios, equipos, bloqueos, ciclos y
horarios institucionales. Todos los datos de negocio se guardan en PostgreSQL mediante la API.

## Tecnologías

| Capa | Tecnología |
|---|---|
| Frontend | Angular 22 (componentes standalone, signals, HttpClient, interceptor JWT) |
| Backend | ASP.NET Core Web API (.NET 11), Entity Framework Core + Npgsql |
| Base de datos | PostgreSQL 16 en Docker (+ pgAdmin) |
| Seguridad | JWT (roles 1 = estudiante, 2 = docente, 3 = encargado), contraseñas con BCrypt |

## Estructura

```
reservas-ues-fmo/
├── backend/ReservasApi/        API REST
│   ├── Controllers/            Auth, Catalogos, Espacios, Reservas, Bloqueos, Horarios, Notificaciones
│   ├── Models/  Data/  DTOs/   Modelos EF Core y DbContext (mapeo a reservas_ues_fmo.sql)
│   └── Services/               Auth, Email, Notificaciones, catálogo inicial
├── frontend/reservas-web/      Aplicación Angular
│   └── src/app/core/services/  Consumo de la API (un servicio por recurso)
├── db/                         Script de la base (tablas, triggers, vistas, funciones, procedimientos)
├── docker-compose.yml          PostgreSQL + pgAdmin
├── iniciar-backend.ps1         Arranca la API con las variables necesarias
└── iniciar-frontend.ps1        Instala dependencias (si faltan) y arranca Angular
```

## Requisitos

- Docker Desktop
- .NET SDK 11
- Node.js 22 o superior y npm
- Windows PowerShell (los scripts son `.ps1`)

## Instalación (solo la primera vez)

```powershell
copy .env.example .env          # credenciales locales de PostgreSQL (no se sube a GitHub)
docker compose up -d            # crea PostgreSQL y ejecuta db/*.sql en un volumen vacío
```

> ⚠ No ejecute `docker compose down -v`: borra el volumen y **todos** los datos registrados.

## Ejecución (cada vez)

Terminal 1 — backend (http://localhost:5092, Swagger en `/swagger`):

```powershell
powershell -ExecutionPolicy Bypass -File .\iniciar-backend.ps1
```

Terminal 2 — frontend (http://localhost:4200):

```powershell
powershell -ExecutionPolicy Bypass -File .\iniciar-frontend.ps1
```

El script del backend inicia los contenedores si están detenidos, lee la contraseña de PostgreSQL
desde el contenedor, genera una clave JWT local en `.jwt-key.local` (excluida de Git) y ejecuta
`dotnet run`. La sesión de PostgreSQL se abre con la zona horaria `America/El_Salvador`.

## Primer uso: registrar un ciclo académico

Los triggers de la base solo aceptan reservas en fechas dentro de un **ciclo académico**.
Antes de la primera reserva:

1. Inicie sesión como encargado.
2. Abra **Horarios institucionales → Ciclos académicos → + Registrar ciclo**.
3. Registre, por ejemplo, `Ciclo II-2026` del `2026-08-01` al `2026-12-31`.

## Guía rápida de demostración

1. **Registro de estudiante**: «Solicitar acceso» → rol Estudiante → carrera → correo `@ues.edu.sv`.
   El código de 6 dígitos aparece en la consola del backend (sin SMTP configurado).
   Confirmar → crear contraseña → iniciar sesión.
2. **Registro de docente**: igual, eligiendo rol Docente y área académica.
3. **Nueva solicitud** (estudiante o docente): espacio, fecha (lunes a viernes, 07:00–12:00 o
   13:00–16:00), asignatura, docente, participantes y motivo. Queda en «Pendiente de revisión».
4. **Encargado → Solicitudes**: «Iniciar revisión» → «Aprobar» o «Rechazar» (motivo obligatorio).
5. **Estudiante/docente → Mis solicitudes**: ve el nuevo estado, el motivo y el historial.
   En **Inicio** aparece la notificación del resultado.
6. **Conflictos**: una segunda solicitud en el mismo horario aprobado se rechaza y el sistema
   propone horarios alternativos del mismo día (RF-15).
7. **Cambio de horario / cancelación** desde «Mis solicitudes»; el encargado aprueba o rechaza el cambio.
8. **Persistencia**: cierre todo, vuelva a ejecutar los dos scripts e inicie sesión: los datos siguen.

## Endpoints principales

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | `/api/auth/login` | público | Inicio de sesión (JWT) |
| POST | `/api/auth/solicitar-acceso` | público | Autorregistro estudiante/docente |
| POST | `/api/auth/confirmar-correo` · `/establecer-contrasena` | público | Verificación de cuenta |
| GET | `/api/espacios` · `/api/espacios/{id}` | todos | Espacios según carrera, área o encargatura |
| PUT · PATCH | `/api/espacios/{id}` · `/api/espacios/{id}/estado` | encargado | Modificar / activar-desactivar |
| GET · POST · PUT · DELETE | `/api/espacios/{id}/equipos[/{idEquipo}]` | encargado | CRUD de equipos |
| GET · POST | `/api/reservas` | según rol | Listar / crear solicitudes |
| PATCH | `/api/reservas/{id}/estado` | encargado | Revisión, aprobación o rechazo |
| POST | `/api/reservas/{id}/cancelar` · `/cambio` | solicitante | Cancelar / pedir cambio de horario |
| POST | `/api/reservas/{id}/cambios/{idCambio}/decision` | encargado | Resolver cambio (procedimiento `sp_registrar_decision`) |
| GET | `/api/reservas/{id}/historial` | dueño o encargado | Historial de estados y decisiones |
| GET | `/api/reservas/disponibilidad` · `/calendario` · `/reporte` | según rol | Disponibilidad, calendario y reportes |
| GET · POST · PATCH | `/api/bloqueos` · `/api/bloqueos/{id}/desactivar` | encargado | Bloqueos temporales |
| GET · POST · PUT | `/api/horarios`, `/api/horarios/ciclos` | encargado | Ciclos y horarios institucionales |
| GET | `/api/notificaciones` | autenticado | Notificaciones del usuario |

## Elementos de base de datos utilizados

- **Triggers**: validación de fecha y ciclo, cruce con horario institucional y con bloqueos,
  máximo 3 adjuntos, historial automático de estados, inmutabilidad de `historial_estado` y `bitacora`.
- **Restricciones de exclusión (GiST)**: sin reservas aprobadas traslapadas ni bloqueos activos traslapados.
- **Procedimientos**: `sp_registrar_decision`, `sp_cancelar_solicitud`, `sp_cerrar_incidencia`.
- **Función**: `fn_conflictos_espacio`. **Vistas**: `vw_solicitudes_detalle`, `vw_ocupacion_espacios`, etc.
- **Índices**: `ix_solicitud_espacio_fecha`, `ix_solicitud_solicitante`, `ix_solicitud_estado`, entre otros.

## Pendiente o parcial (declarado)

- Envío real de correo (SMTP): sin configurar; los códigos y notificaciones se muestran en la
  consola del backend y las notificaciones quedan en el panel del usuario.
- Recuperación de contraseña, gestión de usuarios (módulo oculto), adjuntos (RF-26),
  incidencias de equipos (RF-28) y solicitudes extraordinarias de autoridades (RF-30) en la interfaz.
- Exportación PDF de reportes: se usa la impresión del navegador («Guardar como PDF»).

## Seguridad

- No suba `.env`, `.jwt-key.local` ni credenciales a GitHub (ya están en `.gitignore`).
- Las contraseñas se guardan como hash BCrypt; el registro público no permite crear encargados.
