using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.DTOs;
using ReservasApi.Models;
using ReservasApi.Services;
using Npgsql;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/reservas")]
[Authorize] //cumplimos rnf 03 con seguridad de acceso: requiere usuario autenticado
public class ReservasController : ControllerBase
{
    private readonly ReservasDbContext _db;
    private readonly NotificacionesService _notificaciones;

    public ReservasController(ReservasDbContext db, NotificacionesService notificaciones)
    {
        _db = db;
        _notificaciones = notificaciones;
    }

    // Obtiene un mensaje legible de los errores lanzados por PostgreSQL
    // (triggers, restricciones de exclusión, procedimientos almacenados).
    private static string MensajeBd(Exception ex)
    {
        var pg = ex as PostgresException ?? ex.InnerException as PostgresException;

        if (pg is not null)
        {
            if (pg.SqlState == "23P01")
            {
                return "Ya existe una reserva aprobada que se traslapa con ese horario en el mismo espacio.";
            }

            return pg.MessageText;
        }

        return ex.InnerException?.Message ?? ex.Message;
    }

    //rf 32 registra una acción en la bitácora de auditoría (tabla inmutable por trigger)
    private void RegistrarBitacora(string accion, int? idSolicitud)
    {
        _db.Bitacoras.Add(new BitacoraModel
        {
            IdUsuario = UserId,
            Accion = accion.Length > 60 ? accion[..60] : accion,
            Entidad = "solicitud",
            IdEntidad = idSolicitud,
            FechaHora = DateTime.Now
        });
    }

    //rf 19 verifica que la fecha pertenezca a un ciclo académico registrado
    private async Task<bool> FechaEnCicloAsync(DateOnly fecha)
    {
        return await _db.Ciclos.AsNoTracking()
            .AnyAsync(c => fecha >= c.FechaInicio && fecha <= c.FechaFin);
    }

    private const string MensajeSinCiclo =
        "La fecha seleccionada no pertenece a ningún ciclo académico registrado. " +
        "El encargado debe registrar el ciclo en «Horarios institucionales».";

    //rf 15 busca franjas alternativas libres de la misma duración para el mismo espacio y fecha
    private async Task<List<string>> BuscarAlternativasAsync(
        int idEspacio,
        DateOnly fecha,
        TimeOnly hi,
        TimeOnly hf,
        int? excluirSolicitudId = null)
    {
        var alternativas = new List<string>();
        var duracion = hf - hi;

        if (duracion <= TimeSpan.Zero)
        {
            return alternativas;
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var ahora = TimeOnly.FromDateTime(DateTime.Now);
        var jornadas = new[] { (MananaInicio, MananaFin), (TardeInicio, TardeFin) };

        foreach (var (inicioJornada, finJornada) in jornadas)
        {
            var inicio = inicioJornada;

            while (inicio.Add(duracion) <= finJornada && inicio >= inicioJornada)
            {
                var fin = inicio.Add(duracion);
                var esLaMisma = inicio == hi && fin == hf;
                var yaPaso = fecha == hoy && inicio <= ahora;

                if (!esLaMisma && !yaPaso &&
                    await ValidarDisponibilidadAsync(idEspacio, fecha, inicio, fin, excluirSolicitudId) is null)
                {
                    alternativas.Add($"{inicio:HH:mm}-{fin:HH:mm}");

                    if (alternativas.Count >= 5)
                    {
                        return alternativas;
                    }
                }

                inicio = inicio.AddMinutes(30);
            }
        }

        return alternativas;
    }

    private static string MensajeConAlternativas(string conflicto, List<string> alternativas)
    {
        return alternativas.Count > 0
            ? $"{conflicto}. Horarios alternativos disponibles ese día: {string.Join(", ", alternativas)}."
            : $"{conflicto}. No hay horarios alternativos de la misma duración ese día.";
    }

    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private short UserRol => short.Parse(User.FindFirstValue(ClaimTypes.Role) ?? "0");

    private static readonly TimeOnly MananaInicio = new(7, 0);
    private static readonly TimeOnly MananaFin = new(12, 0);
    private static readonly TimeOnly TardeInicio = new(13, 0);
    private static readonly TimeOnly TardeFin = new(16, 0);

    //rf 05, rf 19, rnf 04, rn 01 y rn 03 valida jornada institucional: lunes a viernes, 07:00-12:00 o 13:00-16:00
    private static bool EstaDentroDeJornada(DateOnly fecha, TimeOnly inicio, TimeOnly fin)
    {
        if (fecha.DayOfWeek == DayOfWeek.Saturday || fecha.DayOfWeek == DayOfWeek.Sunday)
        {
            return false;
        }

        if (fin <= inicio)
        {
            return false;
        }

        var enManana = inicio >= MananaInicio && fin <= MananaFin;
        var enTarde = inicio >= TardeInicio && fin <= TardeFin;
        return enManana || enTarde;
    }

    private static string ObtenerDiaSemana(DateOnly fecha)
    {
        if (fecha.DayOfWeek == DayOfWeek.Monday) return "lunes";
        if (fecha.DayOfWeek == DayOfWeek.Tuesday) return "martes";
        if (fecha.DayOfWeek == DayOfWeek.Wednesday) return "miercoles";
        if (fecha.DayOfWeek == DayOfWeek.Thursday) return "jueves";
        if (fecha.DayOfWeek == DayOfWeek.Friday) return "viernes";
        if (fecha.DayOfWeek == DayOfWeek.Saturday) return "sabado";
        return "domingo";
    }

    //rf 25, rn 11 y rn 12 verifica acceso por carrera (estudiante), área académica (docente) o encargatura (encargado)
    private async Task<bool> UsuarioTieneAccesoEspacioAsync(UsuarioModel usuario, EspacioModel espacio)
    {
        if (usuario.IdRol == 3)
        {
            return espacio.IdEncargado == usuario.IdUsuario;
        }

        if (usuario.IdRol == 1 && usuario.IdCarrera.HasValue)
        {
            return await _db.AccesosEspacio.AsNoTracking().AnyAsync(a => a.IdEspacio == espacio.IdEspacio && a.IdCarrera == usuario.IdCarrera.Value);
        }

        if (usuario.IdRol == 2 && usuario.IdArea.HasValue)
        {
            return await _db.AccesosEspacio.AsNoTracking().AnyAsync(a => a.IdEspacio == espacio.IdEspacio && a.IdArea == usuario.IdArea.Value);
        }

        return false;
    }

    //rf 05, rf 07, rf 16, rf 21 y rn 07 valida que no existan reservas aprobadas traslapadas, bloqueos activos ni horarios institucionales
    private async Task<string?> ValidarDisponibilidadAsync(
        int idEspacio,
        DateOnly fecha,
        TimeOnly hi,
        TimeOnly hf,
        int? excluirSolicitudId = null)
    {
        var choqueReservaAprobada = await _db.Solicitudes.AsNoTracking().AnyAsync(s => s.IdEspacio == idEspacio &&
            s.Fecha == fecha &&
            s.IdEstado == 3 &&
            (!excluirSolicitudId.HasValue || s.IdSolicitud != excluirSolicitudId.Value) &&
            hi < s.HoraFin &&
            hf > s.HoraInicio);
        if (choqueReservaAprobada)
        {
            return "Conflicto: ya existe una reserva aprobada en ese horario";
        }

        var inicioTs = fecha.ToDateTime(hi);
        var finTs = fecha.ToDateTime(hf);
        var choqueBloqueo = await _db.Bloqueos.AsNoTracking().AnyAsync(b => b.IdEspacio == idEspacio && b.Activo && inicioTs < b.Fin && finTs > b.Inicio);
        if (choqueBloqueo)
        {
            return "Conflicto: el espacio tiene un bloqueo activo en ese período";
        }

        var diaSemana = ObtenerDiaSemana(fecha);
        var choqueHorario = await _db.HorariosInstitucionales.AsNoTracking().Include(h => h.Ciclo).AnyAsync(h => h.IdEspacio == idEspacio &&
            h.DiaSemana == diaSemana &&
            h.Ciclo != null &&
            fecha >= h.Ciclo.FechaInicio &&
            fecha <= h.Ciclo.FechaFin &&
            hi < h.HoraFin &&
            hf > h.HoraInicio);
        if (choqueHorario)
        {
            return "Conflicto: el espacio tiene un horario institucional programado";
        }

        return null;
    }

    [HttpGet]
    //rf 11, rf 13, rf 14 y rnf 03 consulta solicitudes propias del usuario o las de los espacios asignados al encargado
    public async Task<IActionResult> Listar([FromQuery] string? estado, [FromQuery] string? busqueda)
    {
        var usuario = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == UserId);
        if (usuario is null)
        {
            return Unauthorized();
        }

        var q = _db.Solicitudes.AsNoTracking()
            .Include(s => s.Espacio)
            .Include(s => s.Carrera)
            .Include(s => s.EstadoSolicitud)
            .Include(s => s.Solicitante)
            .Include(s => s.Decisiones)
            .Include(s => s.CambiosSolicitud)
            .AsQueryable();

        if (UserRol is 1 or 2)
        {
            q = q.Where(s => s.IdSolicitante == UserId);
        }
        else if (UserRol == 3)
        {
            q = q.Where(s => s.Espacio != null && s.Espacio.IdEncargado == UserId);
        }
        else
        {
            return Forbid();
        }

        if (!string.IsNullOrWhiteSpace(estado) && estado != "Todos")
        {
            q = q.Where(s => s.EstadoSolicitud != null && (s.EstadoSolicitud.NombreEstado == estado || s.EstadoSolicitud.CodigoEstado == estado));
        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var b = busqueda.Trim().ToLower();
            q = q.Where(s =>
                (s.Espacio != null && s.Espacio.Nombre.ToLower().Contains(b)) ||
                s.Asignatura.ToLower().Contains(b) ||
                s.DocenteResponsable.ToLower().Contains(b) ||
                (s.Solicitante != null && s.Solicitante.Nombre.ToLower().Contains(b)));
        }

        var list = await q.OrderByDescending(s => s.Fecha).ThenByDescending(s => s.HoraInicio).Take(200).Select(s => new ReservaListadoDto
            {
                IdSolicitud = s.IdSolicitud,
                IdEspacio = s.IdEspacio,
                IdCarrera = s.IdCarrera,
                Asignatura = s.Asignatura,
                DocenteResponsable = s.DocenteResponsable,
                Motivo = s.Motivo,
                Tipo = s.Tipo,
                Fecha = s.Fecha.ToString("yyyy-MM-dd"),
                HoraInicio = s.HoraInicio.ToString("HH:mm"),
                HoraFin = s.HoraFin.ToString("HH:mm"),
                Participantes = s.Participantes,
                IdEstado = s.IdEstado,
                CodigoEstado = s.EstadoSolicitud != null ? s.EstadoSolicitud.CodigoEstado : string.Empty,
                NombreEstado = s.EstadoSolicitud != null ? s.EstadoSolicitud.NombreEstado : string.Empty,
                NombreEspacio = s.Espacio != null ? s.Espacio.Nombre : string.Empty,
                NombreCarrera = s.Carrera != null ? s.Carrera.Nombre : string.Empty,
                Solicitante = s.Solicitante != null ? s.Solicitante.Nombre : string.Empty,
                MotivoDecision = s.Decisiones
                    .OrderByDescending(d => d.FechaHora)
                    .Select(d => d.Motivo)
                    .FirstOrDefault(),
                CambioPendiente = s.CambiosSolicitud
                    .Where(c => c.Estado == "pendiente")
                    .OrderByDescending(c => c.FechaSolicitud)
                    .Select(c => new CambioPendienteDto
                    {
                        IdCambio = c.IdCambio,
                        NuevaFecha = c.NuevaFecha.ToString("yyyy-MM-dd"),
                        NuevaHoraInicio = c.NuevaHoraInicio.ToString("HH:mm"),
                        NuevaHoraFin = c.NuevaHoraFin.ToString("HH:mm"),
                        Estado = c.Estado
                    })
                    .FirstOrDefault()
            })
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}/historial")]
    //rf 11, rf 13, rf 14 y rf 32 consulta el historial de cambios de estado, decisiones y solicitudes de cambio de horario
    public async Task<IActionResult> Historial(int id)
    {
        var solicitud = await _db.Solicitudes.AsNoTracking()
            .Include(s => s.Espacio)
            .FirstOrDefaultAsync(s => s.IdSolicitud == id);

        if (solicitud is null)
        {
            return NotFound(new { error = "Solicitud no encontrada" });
        }

        var esSolicitante = (UserRol is 1 or 2) && solicitud.IdSolicitante == UserId;
        var esEncargadoDelEspacio = UserRol == 3 && solicitud.Espacio != null && solicitud.Espacio.IdEncargado == UserId;

        if (!esSolicitante && !esEncargadoDelEspacio)
        {
            return Forbid();
        }

        var historialEstados = await _db.HistorialesEstado.AsNoTracking()
            .Include(h => h.Usuario)
            .Include(h => h.EstadoAnteriorNavigation)
            .Include(h => h.EstadoNuevoNavigation)
            .Where(h => h.IdSolicitud == id)
            .OrderBy(h => h.FechaHora)
            .ThenBy(h => h.IdHistorial)
            .Select(h => new HistorialEstadoItemDto
            {
                IdHistorial = h.IdHistorial,
                IdUsuario = h.IdUsuario,
                Usuario = h.Usuario != null ? h.Usuario.Nombre : string.Empty,
                EstadoAnterior = h.EstadoAnterior,
                NombreEstadoAnterior = h.EstadoAnteriorNavigation != null ? h.EstadoAnteriorNavigation.NombreEstado : null,
                EstadoNuevo = h.EstadoNuevo,
                NombreEstadoNuevo = h.EstadoNuevoNavigation != null ? h.EstadoNuevoNavigation.NombreEstado : string.Empty,
                Motivo = h.Motivo,
                FechaHora = h.FechaHora.ToString("yyyy-MM-dd HH:mm:ss")
            })
            .ToListAsync();

        var decisiones = await _db.Decisiones.AsNoTracking()
            .Include(d => d.Encargado)
            .Where(d => d.IdSolicitud == id)
            .OrderByDescending(d => d.FechaHora)
            .Select(d => new DecisionItemDto
            {
                IdDecision = d.IdDecision,
                IdCambio = d.IdCambio,
                TipoDecision = d.TipoDecision,
                IdEncargado = d.IdEncargado,
                Encargado = d.Encargado != null ? d.Encargado.Nombre : string.Empty,
                Resultado = d.Resultado,
                Motivo = d.Motivo,
                FechaHora = d.FechaHora.ToString("yyyy-MM-dd HH:mm:ss")
            })
            .ToListAsync();

        var cambiosHorario = await _db.CambiosSolicitud.AsNoTracking()
            .Where(c => c.IdSolicitud == id)
            .OrderByDescending(c => c.FechaSolicitud)
            .Select(c => new CambioHorarioItemDto
            {
                IdCambio = c.IdCambio,
                NuevaFecha = c.NuevaFecha.ToString("yyyy-MM-dd"),
                NuevaHoraInicio = c.NuevaHoraInicio.ToString("HH:mm"),
                NuevaHoraFin = c.NuevaHoraFin.ToString("HH:mm"),
                Estado = c.Estado,
                FechaSolicitud = c.FechaSolicitud.ToString("yyyy-MM-dd HH:mm:ss")
            })
            .ToListAsync();

        return Ok(new HistorialSolicitudDto
        {
            IdSolicitud = id,
            HistorialEstados = historialEstados,
            Decisiones = decisiones,
            CambiosHorario = cambiosHorario
        });
    }

    [HttpPost]
    //rf 03, rf 04, rf 05, rf 14, rf 19, rf 25, rnf 03 y rnf 04 registra solicitud validando datos, capacidad, jornada y cruces
    public async Task<IActionResult> Crear([FromBody] CrearSolicitudDto body)
    {
        if (UserRol is not (1 or 2))
        {
            return Forbid();
        }

        var usuario = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == UserId);
        if (usuario is null)
        {
            return Unauthorized();
        }

        if (!DateOnly.TryParse(body.Fecha, out var fecha))
        {
            return BadRequest(new { error = "Fecha inválida" });
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (fecha < hoy)
        {
            return BadRequest(new { error = "No se permiten reservas en fechas pasadas" });
        }

        if (!TimeOnly.TryParse(body.HoraInicio, out var hi) || !TimeOnly.TryParse(body.HoraFin, out var hf))
        {
            return BadRequest(new { error = "Horario inválido" });
        }

        if (fecha == hoy && hi <= TimeOnly.FromDateTime(DateTime.Now))
        {
            return BadRequest(new { error = "La hora de inicio ya ha pasado" });
        }

        if (!EstaDentroDeJornada(fecha, hi, hf))
        {
            return BadRequest(new { error = "El horario debe ser de lunes a viernes entre 07:00-12:00 o 13:00-16:00" });
        }

        if (string.IsNullOrWhiteSpace(body.Asignatura) ||
            string.IsNullOrWhiteSpace(body.DocenteResponsable) ||
            string.IsNullOrWhiteSpace(body.Motivo))
        {
            return BadRequest(new { error = "Asignatura, docente responsable y motivo son obligatorios" });
        }

        if (body.Participantes <= 0)
        {
            return BadRequest(new { error = "La cantidad de participantes debe ser mayor a 0" });
        }

        var espacio = await _db.Espacios.AsNoTracking()
            .FirstOrDefaultAsync(e => e.IdEspacio == body.IdEspacio && e.Estado == "activo");
        if (espacio is null)
        {
            return BadRequest(new { error = "Espacio no válido o desactivado" });
        }

        if (!await UsuarioTieneAccesoEspacioAsync(usuario, espacio))
        {
            return Forbid();
        }

        if (body.Participantes > espacio.Capacidad)
        {
            return BadRequest(new { error = $"La capacidad máxima del espacio es {espacio.Capacidad}" });
        }

        int? idCarrera = body.IdCarrera;
        if (usuario.IdRol == 1)
        {
            idCarrera = usuario.IdCarrera;
        }
        else if (idCarrera is <= 0)
        {
            idCarrera = null;
        }

        if (idCarrera.HasValue)
        {
            var existeCarrera = await _db.Carreras.AsNoTracking().AnyAsync(c => c.IdCarrera == idCarrera.Value);
            if (!existeCarrera)
            {
                return BadRequest(new { error = "Carrera no válida" });
            }
        }

        if (!await FechaEnCicloAsync(fecha))
        {
            return BadRequest(new { error = MensajeSinCiclo });
        }

        var conflicto = await ValidarDisponibilidadAsync(body.IdEspacio, fecha, hi, hf);
        if (conflicto is not null)
        {
            var alternativas = await BuscarAlternativasAsync(body.IdEspacio, fecha, hi, hf);
            return Conflict(new { error = MensajeConAlternativas(conflicto, alternativas), alternativas });
        }

        var tipoSolicitud = string.IsNullOrWhiteSpace(body.Tipo) ? "ordinaria" : body.Tipo.Trim().ToLower();
        if (tipoSolicitud is not ("ordinaria" or "excepcional"))
        {
            tipoSolicitud = "ordinaria";
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        //rf 13 y rf 32 pasa id_usuario a la sesión de BD para triggers de historial y bitácora
        await _db.Database.ExecuteSqlAsync($"SELECT set_config('app.id_usuario', {UserId.ToString()}, true)");

        var solicitud = new SolicitudModel
        {
            IdSolicitante = UserId,
            IdEspacio = body.IdEspacio,
            IdCarrera = idCarrera,
            Fecha = fecha,
            HoraInicio = hi,
            HoraFin = hf,
            Asignatura = body.Asignatura.Trim(),
            DocenteResponsable = body.DocenteResponsable.Trim(),
            Participantes = body.Participantes,
            Motivo = body.Motivo.Trim(),
            Tipo = tipoSolicitud,
            IdEstado = 1, //rf 03 y rf 14 inicia siempre como pendiente_revision (nunca aprueba automáticamente)
            FechaRegistro = DateTime.Now
        };

        _db.Solicitudes.Add(solicitud);

        try
        {
            await _db.SaveChangesAsync();
            RegistrarBitacora("CREAR_SOLICITUD", solicitud.IdSolicitud);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            await tx.RollbackAsync();
            return Conflict(new { error = MensajeBd(ex) });
        }

        return StatusCode(201, new
        {
            id_solicitud = solicitud.IdSolicitud,
            id_estado = solicitud.IdEstado,
            message = "Solicitud registrada como pendiente de revisión"
        });
    }

    [HttpPatch("{id:int}/estado")]
    //rf 07, rf 08, rf 14, rn 04, rn 05 y rn 12 permite al encargado revisar, aprobar o rechazar una solicitud de su espacio
    public async Task<IActionResult> CambiarEstado(int id, [FromBody] DecisionSolicitudDto body)
    {
        if (UserRol != 3)
        {
            return Forbid();
        }

        var solicitud = await _db.Solicitudes
            .Include(s => s.Espacio)
            .FirstOrDefaultAsync(s => s.IdSolicitud == id);

        if (solicitud is null)
        {
            return NotFound(new { error = "Solicitud no encontrada" });
        }

        if (solicitud.Espacio is null || solicitud.Espacio.IdEncargado != UserId)
        {
            return Forbid();
        }

        if (body.IdEstado is not (2 or 3 or 4))
        {
            return BadRequest(new { error = "Estado no válido para revisión de encargado (use 2, 3 o 4)" });
        }

        //rf 14 solo se revisan solicitudes pendientes o en revisión; "En revisión" solo desde pendiente
        if (solicitud.IdEstado is not (1 or 2) || (body.IdEstado == 2 && solicitud.IdEstado != 1))
        {
            return BadRequest(new { error = "La solicitud ya fue resuelta o cancelada; no se puede cambiar su estado." });
        }

        if (body.IdEstado == 4 && string.IsNullOrWhiteSpace(body.Motivo))
        {
            return BadRequest(new { error = "El motivo es obligatorio cuando se rechaza una solicitud" });
        }

        if (body.IdEstado == 3)
        {
            if (!EstaDentroDeJornada(solicitud.Fecha, solicitud.HoraInicio, solicitud.HoraFin))
            {
                return BadRequest(new { error = "La reserva debe respetar la jornada de lunes a viernes, de 07:00 a 12:00 o de 13:00 a 16:00" });
            }
            var conflicto = await ValidarDisponibilidadAsync(
                solicitud.IdEspacio,
                solicitud.Fecha,
                solicitud.HoraInicio,
                solicitud.HoraFin,
                solicitud.IdSolicitud);

            if (conflicto is not null)
            {
                return Conflict(new { error = $"No se puede aprobar: {conflicto}" });
            }
        }

        var estadoAnterior = solicitud.IdEstado;

        await using var tx = await _db.Database.BeginTransactionAsync();
        //rf 13 y rf 32 registra contexto de usuario responsable en la transacción
        await _db.Database.ExecuteSqlAsync($"SELECT set_config('app.id_usuario', {UserId.ToString()}, true)");

        solicitud.IdEstado = body.IdEstado;

        if (body.IdEstado is 3 or 4)
        {
            var decision = new DecisionModel
            {
                IdSolicitud = solicitud.IdSolicitud,
                IdCambio = null,
                TipoDecision = "solicitud_inicial",
                IdEncargado = UserId,
                Resultado = body.IdEstado == 3 ? "aprobada" : "rechazada",
                Motivo = string.IsNullOrWhiteSpace(body.Motivo) ? null : body.Motivo.Trim(),
                FechaHora = DateTime.Now
            };
            _db.Decisiones.Add(decision);
        }

        RegistrarBitacora(
            body.IdEstado == 2 ? "INICIAR_REVISION" : body.IdEstado == 3 ? "APROBAR_SOLICITUD" : "RECHAZAR_SOLICITUD",
            solicitud.IdSolicitud);

        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException ex)
        {
            await tx.RollbackAsync();
            solicitud.IdEstado = estadoAnterior;
            return Conflict(new { error = MensajeBd(ex) });
        }

        //rf 10 comunica el resultado al solicitante (panel del sistema y correo si hay SMTP)
        if (body.IdEstado is 3 or 4)
        {
            var aprobada = body.IdEstado == 3;
            var asunto = $"Solicitud SOL-{solicitud.IdSolicitud:000} {(aprobada ? "aprobada" : "rechazada")}: {solicitud.Espacio?.Nombre} {solicitud.Fecha:yyyy-MM-dd} {solicitud.HoraInicio:HH:mm}-{solicitud.HoraFin:HH:mm}";
            var detalle = aprobada
                ? "Tu solicitud de reserva fue aprobada por el encargado del espacio."
                : $"Tu solicitud de reserva fue rechazada. Motivo: {body.Motivo?.Trim()}";
            await _notificaciones.NotificarAsync(solicitud.IdSolicitante, solicitud.IdSolicitud, "resultado", asunto, detalle);
        }

        return Ok(new { id_solicitud = solicitud.IdSolicitud, id_estado = solicitud.IdEstado });
    }

    [HttpPost("{id:int}/cambio")]
    //rf 05, rf 09, rn 09 y cu 10 permite al solicitante pedir cambio de fecha u horario sobre una reserva aprobada
    public async Task<IActionResult> SolicitarCambio(int id, [FromBody] SolicitarCambioDto body)
    {
        if (UserRol is not (1 or 2))
        {
            return Forbid();
        }

        var solicitud = await _db.Solicitudes.FirstOrDefaultAsync(s => s.IdSolicitud == id);
        if (solicitud is null)
        {
            return NotFound(new { error = "Solicitud no encontrada" });
        }

        if (solicitud.IdSolicitante != UserId)
        {
            return Forbid();
        }

        if (solicitud.IdEstado != 3)
        {
            return BadRequest(new { error = "Solo se pueden solicitar cambios de fecha u horario sobre reservas aprobadas" });
        }

        if (!DateOnly.TryParse(body.NuevaFecha, out var nuevaFecha))
        {
            return BadRequest(new { error = "Nueva fecha inválida" });
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (nuevaFecha < hoy)
        {
            return BadRequest(new { error = "No se permiten cambios a fechas pasadas" });
        }

        if (!TimeOnly.TryParse(body.NuevaHoraInicio, out var hi) || !TimeOnly.TryParse(body.NuevaHoraFin, out var hf))
        {
            return BadRequest(new { error = "Nuevo horario inválido" });
        }

        if (nuevaFecha == hoy && hi <= TimeOnly.FromDateTime(DateTime.Now))
        {
            return BadRequest(new { error = "La nueva hora de inicio ya ha pasado" });
        }

        if (!EstaDentroDeJornada(nuevaFecha, hi, hf))
        {
            return BadRequest(new { error = "El nuevo horario debe ser de lunes a viernes entre 07:00-12:00 o 13:00-16:00" });
        }

        var yaExistePendiente = await _db.CambiosSolicitud
            .AnyAsync(c => c.IdSolicitud == id && c.Estado == "pendiente");
        if (yaExistePendiente)
        {
            return Conflict(new { error = "Ya existe una solicitud de cambio pendiente de revisión para esta reserva" });
        }

        if (!await FechaEnCicloAsync(nuevaFecha))
        {
            return BadRequest(new { error = MensajeSinCiclo });
        }

        var conflicto = await ValidarDisponibilidadAsync(solicitud.IdEspacio, nuevaFecha, hi, hf, solicitud.IdSolicitud);
        if (conflicto is not null)
        {
            var alternativas = await BuscarAlternativasAsync(solicitud.IdEspacio, nuevaFecha, hi, hf, solicitud.IdSolicitud);
            return Conflict(new { error = MensajeConAlternativas($"El nuevo horario no está disponible: {conflicto}", alternativas), alternativas });
        }

        var cambio = new CambioSolicitudModel
        {
            IdSolicitud = solicitud.IdSolicitud,
            NuevaFecha = nuevaFecha,
            NuevaHoraInicio = hi,
            NuevaHoraFin = hf,
            Estado = "pendiente",
            FechaSolicitud = DateTime.Now
        };

        _db.CambiosSolicitud.Add(cambio);
        RegistrarBitacora("SOLICITAR_CAMBIO_HORARIO", solicitud.IdSolicitud);
        await _db.SaveChangesAsync();

        return StatusCode(201, new
        {
            id_cambio = cambio.IdCambio,
            id_solicitud = solicitud.IdSolicitud,
            estado = cambio.Estado,
            message = "Cambio de fecha u horario registrado y pendiente de revisión del encargado"
        });
    }

    [HttpPost("{id:int}/cambios/{idCambio:int}/decision")]
    //rf 08, rf 09, rn 09 y cu 08 permite al encargado aprobar o rechazar un cambio de fecha u horario
    public async Task<IActionResult> ResolverCambio(int id, int idCambio, [FromBody] ResolverCambioDto body)
    {
        if (UserRol != 3)
        {
            return Forbid();
        }

        var solicitud = await _db.Solicitudes
            .Include(s => s.Espacio)
            .FirstOrDefaultAsync(s => s.IdSolicitud == id);
        if (solicitud is null)
        {
            return NotFound(new { error = "Solicitud no encontrada" });
        }

        if (solicitud.Espacio is null || solicitud.Espacio.IdEncargado != UserId)
        {
            return Forbid();
        }

        var cambio = await _db.CambiosSolicitud
            .FirstOrDefaultAsync(c => c.IdCambio == idCambio && c.IdSolicitud == id);
        if (cambio is null)
        {
            return NotFound(new { error = "Cambio de horario no encontrado para esta solicitud" });
        }

        if (cambio.Estado != "pendiente")
        {
            return BadRequest(new { error = $"El cambio ya fue resuelto con estado '{cambio.Estado}'" });
        }

        var resultado = body.Aprobar ? "aprobada" : "rechazada";
        if (!body.Aprobar && string.IsNullOrWhiteSpace(body.Motivo))
        {
            return BadRequest(new { error = "El motivo es obligatorio cuando se rechaza un cambio de horario" });
        }

        if (body.Aprobar)
        {
            if (!EstaDentroDeJornada(cambio.NuevaFecha, cambio.NuevaHoraInicio, cambio.NuevaHoraFin))
            {
                return BadRequest(new { error = "El cambio debe respetar la jornada de lunes a viernes, de 07:00 a 12:00 o de 13:00 a 16:00" });
            }
            var conflicto = await ValidarDisponibilidadAsync(
                solicitud.IdEspacio,
                cambio.NuevaFecha,
                cambio.NuevaHoraInicio,
                cambio.NuevaHoraFin,
                solicitud.IdSolicitud);

            if (conflicto is not null)
            {
                return Conflict(new { error = $"No se puede aprobar el cambio: {conflicto}" });
            }
        }

        try
        {
            var motivoLimpio = string.IsNullOrWhiteSpace(body.Motivo) ? null : body.Motivo.Trim();
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"CALL sp_registrar_decision({id}, {UserId}, {resultado}, {motivoLimpio}, {idCambio})");
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is PostgresException)
        {
            return Conflict(new { error = MensajeBd(ex) });
        }

        RegistrarBitacora(body.Aprobar ? "APROBAR_CAMBIO_HORARIO" : "RECHAZAR_CAMBIO_HORARIO", id);
        await _db.SaveChangesAsync();

        var actualizada = await _db.Solicitudes.AsNoTracking().FirstOrDefaultAsync(s => s.IdSolicitud == id);

        //rf 10 notifica al solicitante el resultado del cambio de horario
        await _notificaciones.NotificarAsync(
            solicitud.IdSolicitante,
            id,
            "cambio",
            $"Cambio de horario {(body.Aprobar ? "aprobado" : "rechazado")}: SOL-{id:000} {solicitud.Espacio?.Nombre} {cambio.NuevaFecha:yyyy-MM-dd} {cambio.NuevaHoraInicio:HH:mm}-{cambio.NuevaHoraFin:HH:mm}",
            body.Aprobar
                ? "El encargado aprobó el cambio de fecha u horario de tu reserva."
                : $"El encargado rechazó el cambio de horario. Motivo: {body.Motivo?.Trim()}");
        return Ok(new
        {
            id_solicitud = id,
            id_cambio = idCambio,
            resultado,
            id_estado = actualizada?.IdEstado ?? solicitud.IdEstado,
            fecha = actualizada?.Fecha.ToString("yyyy-MM-dd"),
            hora_inicio = actualizada?.HoraInicio.ToString("HH:mm"),
            hora_fin = actualizada?.HoraFin.ToString("HH:mm")
        });
    }

    [HttpPost("{id:int}/cancelar")]
    //rf 07, rf 09, rf 14 y cu 09 cancela una reserva/solicitud y libera el horario
    public async Task<IActionResult> Cancelar(int id, [FromBody] CancelarSolicitudDto? body)
    {
        if (UserRol is not (1 or 2))
        {
            return Forbid();
        }

        var solicitud = await _db.Solicitudes.AsNoTracking()
            .Include(s => s.Espacio)
            .FirstOrDefaultAsync(s => s.IdSolicitud == id);
        if (solicitud is null)
        {
            return NotFound(new { error = "Solicitud no encontrada" });
        }

        if (solicitud.IdSolicitante != UserId)
        {
            return Forbid();
        }

        try
        {
            var motivoLimpio = string.IsNullOrWhiteSpace(body?.Motivo) ? null : body!.Motivo.Trim();
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"CALL sp_cancelar_solicitud({id}, {UserId}, {motivoLimpio})");
        }
        catch (DbUpdateException ex)
        {
            return Conflict(new { error = MensajeBd(ex) });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = MensajeBd(ex) });
        }

        //rf 10 informa al encargado del espacio que el horario quedó libre
        if (solicitud.Espacio is not null)
        {
            await _notificaciones.NotificarAsync(
                solicitud.Espacio.IdEncargado,
                id,
                "cancelacion",
                $"Reserva cancelada por el solicitante: SOL-{id:000} {solicitud.Espacio?.Nombre} {solicitud.Fecha:yyyy-MM-dd} {solicitud.HoraInicio:HH:mm}-{solicitud.HoraFin:HH:mm}",
                string.IsNullOrWhiteSpace(body?.Motivo) ? "Sin motivo indicado." : $"Motivo: {body!.Motivo!.Trim()}");
        }

        return Ok(new
        {
            id_solicitud = id,
            id_estado = 5,
            codigo_estado = "cancelada",
            message = "Solicitud cancelada correctamente"
        });
    }

    [HttpGet("estados")]
    //rf 14 obtiene catálogo de estados de solicitud
    public async Task<IActionResult> Estados()
    {
        var estados = await _db.EstadosSolicitud.AsNoTracking()
            .OrderBy(e => e.IdEstado)
            .Select(e => new
            {
                id_estado = e.IdEstado,
                codigo_estado = e.CodigoEstado,
                nombre_estado = e.NombreEstado
            })
            .ToListAsync();
        return Ok(estados);
    }

    [HttpGet("carreras")]
    //rf 03 y rf 25 obtiene catálogo de carreras académicas
    public async Task<IActionResult> Carreras()
    {
        var carreras = await _db.Carreras.AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new
            {
                id_carrera = c.IdCarrera,
                nombre = c.Nombre
            })
            .ToListAsync();

        return Ok(carreras);
    }

    [HttpGet("disponibilidad")]
    //rf 05, rf 06, rf 07, rf 16, rf 21 y rnf 02 consulta reservas, bloqueos y horarios institucionales de un espacio y fecha
    public async Task<IActionResult> Disponibilidad([FromQuery] int id_espacio, [FromQuery] string fecha)
    {
        if (!DateOnly.TryParse(fecha, out var f))
        {
            return BadRequest(new { error = "Fecha inválida" });
        }

        var usuario = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == UserId);
        var espacio = await _db.Espacios.AsNoTracking().FirstOrDefaultAsync(e => e.IdEspacio == id_espacio);
        if (usuario == null || usuario.EstadoCuenta != "activa" || usuario.IdRol != UserRol || espacio == null || !await UsuarioTieneAccesoEspacioAsync(usuario, espacio)) return Forbid();

        var reservas = await _db.Solicitudes.AsNoTracking()
            .Include(s => s.EstadoSolicitud)
            .Include(s => s.Solicitante)
            .Where(s => s.IdEspacio == id_espacio && s.Fecha == f && s.IdEstado <= 3)
            .OrderBy(s => s.HoraInicio)
            .Select(s => new
            {
                hora_inicio = s.HoraInicio.ToString("HH:mm"),
                hora_fin = s.HoraFin.ToString("HH:mm"),
                codigo_estado = s.EstadoSolicitud != null ? s.EstadoSolicitud.CodigoEstado : string.Empty,
                nombre_estado = s.EstadoSolicitud != null ? s.EstadoSolicitud.NombreEstado : string.Empty,
                solicitante = s.Solicitante != null ? s.Solicitante.Nombre : string.Empty,
                asignatura = s.Asignatura,
                motivo = s.Motivo
            })
            .ToListAsync();

        var inicioDia = f.ToDateTime(TimeOnly.MinValue);
        var finDia = f.ToDateTime(TimeOnly.MaxValue);

        var bloqueos = await _db.Bloqueos.AsNoTracking()
            .Where(b => b.IdEspacio == id_espacio && b.Activo && b.Inicio <= finDia && b.Fin >= inicioDia)
            .OrderBy(b => b.Inicio)
            .Select(b => new
            {
                id_bloqueo = b.IdBloqueo,
                motivo = b.Motivo,
                inicio = b.Inicio,
                fin = b.Fin
            })
            .ToListAsync();

        var diaSemana = ObtenerDiaSemana(f);
        var horarios = await _db.HorariosInstitucionales.AsNoTracking()
            .Include(h => h.Ciclo)
            .Where(h => h.IdEspacio == id_espacio &&
                        h.DiaSemana == diaSemana &&
                        h.Ciclo != null &&
                        f >= h.Ciclo.FechaInicio &&
                        f <= h.Ciclo.FechaFin)
            .OrderBy(h => h.HoraInicio)
            .Select(h => new
            {
                id_horario = h.IdHorario,
                dia_semana = h.DiaSemana,
                hora_inicio = h.HoraInicio.ToString("HH:mm"),
                hora_fin = h.HoraFin.ToString("HH:mm"),
                asignatura = h.Asignatura,
                docente_titular = h.DocenteTitular
            })
            .ToListAsync();

        return Ok(new
        {
            fecha = f.ToString("yyyy-MM-dd"),
            id_espacio,
            reservas,
            bloqueos,
            horarios_institucionales = horarios
        });
    }

    [HttpGet("calendario")]
    //rf 06 y rf 07 consulta ocupación diaria y resumen mensual de reservas
    public async Task<IActionResult> Calendario([FromQuery] string fecha, [FromQuery] int? id_espacio)
    {
        if (!DateOnly.TryParse(fecha, out var f))
        {
            return BadRequest(new { error = "Fecha inválida (yyyy-MM-dd)" });
        }

        if (id_espacio is not > 0) return BadRequest(new { error = "Seleccione un espacio autorizado" });
        var usuario = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == UserId);
        var espacio = await _db.Espacios.AsNoTracking().FirstOrDefaultAsync(e => e.IdEspacio == id_espacio.Value);
        if (usuario == null || usuario.EstadoCuenta != "activa" || usuario.IdRol != UserRol || espacio == null || !await UsuarioTieneAccesoEspacioAsync(usuario, espacio)) return Forbid();

        var q = _db.Solicitudes.AsNoTracking()
            .Include(s => s.EstadoSolicitud)
            .Include(s => s.Solicitante)
            .Include(s => s.Espacio)
            .Where(s => s.Fecha == f && s.IdEstado <= 3);

        if (id_espacio is > 0)
        {
            q = q.Where(s => s.IdEspacio == id_espacio.Value);
        }

        var list = await q.OrderBy(s => s.HoraInicio)
            .Select(s => new
            {
                id_solicitud = s.IdSolicitud,
                id_espacio = s.IdEspacio,
                nombre_espacio = s.Espacio != null ? s.Espacio.Nombre : string.Empty,
                fecha = s.Fecha.ToString("yyyy-MM-dd"),
                hora_inicio = s.HoraInicio.ToString("HH:mm"),
                hora_fin = s.HoraFin.ToString("HH:mm"),
                nombre_estado = s.EstadoSolicitud != null ? s.EstadoSolicitud.NombreEstado : string.Empty,
                solicitante = s.Solicitante != null ? s.Solicitante.Nombre : string.Empty,
                asignatura = s.Asignatura,
                motivo = s.Motivo
            })
            .ToListAsync();

        var inicioMes = new DateOnly(f.Year, f.Month, 1);
        var finMes = inicioMes.AddMonths(1).AddDays(-1);

        var qMes = _db.Solicitudes.AsNoTracking()
            .Where(s => s.Fecha >= inicioMes && s.Fecha <= finMes && s.IdEstado <= 3);

        if (id_espacio is > 0)
        {
            qMes = qMes.Where(s => s.IdEspacio == id_espacio.Value);
        }

        var porDia = await qMes.GroupBy(s => s.Fecha)
            .Select(g => new
            {
                fecha = g.Key.ToString("yyyy-MM-dd"),
                total = g.Count()
            })
            .ToListAsync();

        return Ok(new
        {
            fecha = f.ToString("yyyy-MM-dd"),
            reservas = list,
            dias_con_reserva = porDia
        });
    }

    [HttpGet("reporte")]
    //rf 11, rf 20 y rn 12 genera datos de reporte por rango de fechas restringido a espacios del encargado si aplica
    public async Task<IActionResult> Reporte([FromQuery] string desde, [FromQuery] string hasta)
    {
        if (UserRol != 3) return Forbid();
        if (!DateOnly.TryParse(desde, out var d1) || !DateOnly.TryParse(hasta, out var d2))
        {
            return BadRequest(new { error = "Rango de fechas inválido" });
        }

        if (d2 < d1)
        {
            return BadRequest(new { error = "hasta debe ser mayor o igual que desde" });
        }

        var q = _db.Solicitudes.AsNoTracking()
            .Include(s => s.EstadoSolicitud)
            .Include(s => s.Espacio)
            .Include(s => s.Solicitante)
            .Where(s => s.Fecha >= d1 && s.Fecha <= d2);

        if (UserRol == 3)
        {
            q = q.Where(s => s.Espacio != null && s.Espacio.IdEncargado == UserId);
        }

        var list = await q.OrderBy(s => s.Fecha)
            .ThenBy(s => s.HoraInicio)
            .Select(s => new
            {
                id_solicitud = s.IdSolicitud,
                fecha = s.Fecha.ToString("yyyy-MM-dd"),
                hora_inicio = s.HoraInicio.ToString("HH:mm"),
                hora_fin = s.HoraFin.ToString("HH:mm"),
                nombre_espacio = s.Espacio != null ? s.Espacio.Nombre : string.Empty,
                nombre_estado = s.EstadoSolicitud != null ? s.EstadoSolicitud.NombreEstado : string.Empty,
                id_estado = s.IdEstado,
                solicitante = s.Solicitante != null ? s.Solicitante.Nombre : string.Empty,
                asignatura = s.Asignatura,
                participantes = s.Participantes
            })
            .ToListAsync();

        var porEstado = list.GroupBy(x => x.nombre_estado).Select(g => new { estado = g.Key, total = g.Count() });
        var porEspacio = list.GroupBy(x => x.nombre_espacio).Select(g => new { espacio = g.Key, total = g.Count() });

        return Ok(new
        {
            desde = d1.ToString("yyyy-MM-dd"),
            hasta = d2.ToString("yyyy-MM-dd"),
            total = list.Count,
            por_estado = porEstado,
            por_espacio = porEspacio,
            detalle = list
        });
    }
}

