
using System.Security.Claims;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;
using Npgsql;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/horarios")]
[Authorize]
public class HorariosController : ControllerBase
{
    private readonly ReservasDbContext _db;

    public HorariosController(ReservasDbContext db)
    {
        _db = db;
    }

    private int UserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id
        ) ? id : 0;

    private short RoleId =>
        short.TryParse(
            User.FindFirstValue(ClaimTypes.Role),
            out var rol
        ) ? rol : (short)0;

    private static readonly Dictionary<short, string> DiasPorNumero = new()
    {
        [1] = "lunes",
        [2] = "martes",
        [3] = "miercoles",
        [4] = "jueves",
        [5] = "viernes",
        [6] = "sabado"
    };

    private static readonly TimeOnly MananaInicio = new(7, 0);
    private static readonly TimeOnly MananaFin = new(12, 0);

    private static readonly TimeOnly TardeInicio = new(13, 0);
    private static readonly TimeOnly TardeFin = new(16, 0);

    // Validar la jornada institucional.
    private static bool EstaDentroDeJornada(
        TimeOnly inicio,
        TimeOnly fin)
    {
        return fin > inicio &&
        (
            (inicio >= MananaInicio && fin <= MananaFin) ||
            (inicio >= TardeInicio && fin <= TardeFin)
        );
    }

    // Consultar únicamente los espacios autorizados.
    private async Task<IQueryable<EspacioModel>?> ConsultarEspacios()
    {
        var usuario = await _db.Set<UsuarioModel>()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdUsuario == UserId);

        if (usuario is null || usuario.IdRol != RoleId)
        {
            return null;
        }

        var espacios = _db.Espacios.AsNoTracking();

        // Encargado.
        if (RoleId == 3)
        {
            return espacios.Where(
                e => e.IdEncargado == UserId
            );
        }

        // Estudiante.
        if (RoleId == 1)
        {
            if (usuario.IdCarrera is null)
            {
                return null;
            }

            return espacios.Where(e =>
                e.Estado == "activo" &&
                e.Accesos.Any(a =>
                    a.IdCarrera == usuario.IdCarrera
                )
            );
        }

        // Docente.
        if (RoleId == 2)
        {
            if (usuario.IdArea is null)
            {
                return null;
            }

            return espacios.Where(e =>
                e.Estado == "activo" &&
                e.Accesos.Any(a =>
                    a.IdArea == usuario.IdArea
                )
            );
        }

        return null;
    }

    // Verificar que el usuario sea encargado.
    private async Task<bool> EsEncargadoAutorizado()
    {
        return RoleId == 3 &&
               UserId > 0 &&
               await _db.Set<UsuarioModel>().AnyAsync(u =>
                   u.IdUsuario == UserId &&
                   u.IdRol == 3
               );
    }

    // RF21 y RF31: consultar horarios institucionales.
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] int? id_espacio,
        [FromQuery] int? id_ciclo)
    {
        var espacios = await ConsultarEspacios();

        if (espacios is null)
        {
            return Forbid();
        }

        var idsEspacios = espacios.Select(e => e.IdEspacio);

        var q = _db.HorariosInstitucionales
            .AsNoTracking()
            .Where(h => idsEspacios.Contains(h.IdEspacio));

        if (id_espacio.HasValue)
        {
            if (id_espacio.Value <= 0)
            {
                return BadRequest(new
                {
                    error = "El espacio seleccionado no es válido."
                });
            }

            if (!await espacios.AnyAsync(
                e => e.IdEspacio == id_espacio.Value))
            {
                return Forbid();
            }

            q = q.Where(h => h.IdEspacio == id_espacio.Value);
        }

        if (id_ciclo.HasValue)
        {
            if (id_ciclo.Value <= 0)
            {
                return BadRequest(new
                {
                    error = "El ciclo seleccionado no es válido."
                });
            }

            q = q.Where(h => h.IdCiclo == id_ciclo.Value);
        }

        var lista = await q
            .OrderBy(h => h.DiaSemana == "lunes" ? 1 :
                          h.DiaSemana == "martes" ? 2 :
                          h.DiaSemana == "miercoles" ? 3 :
                          h.DiaSemana == "jueves" ? 4 :
                          h.DiaSemana == "viernes" ? 5 : 6)
            .ThenBy(h => h.HoraInicio)
            .Select(h => new
            {
                id_horario = h.IdHorario,
                id_espacio = h.IdEspacio,

                nombre_espacio = h.Espacio != null
                    ? h.Espacio.Nombre
                    : null,

                asignatura = h.Asignatura,

                docente_titular = h.DocenteTitular,

                id_ciclo = h.IdCiclo,

                nombre_ciclo = h.Ciclo != null
                    ? h.Ciclo.Nombre
                    : null,

                dia_semana = h.DiaSemana,

                hora_inicio = h.HoraInicio.ToString("HH:mm"),

                hora_fin = h.HoraFin.ToString("HH:mm")

            }).ToListAsync();

        return Ok(lista);
    }

    // Consultar ciclos académicos existentes.
    [HttpGet("ciclos")]
    public async Task<IActionResult> Ciclos()
    {
        var espacios = await ConsultarEspacios();

        if (espacios is null)
        {
            return Forbid();
        }

        var ciclos = await _db.Ciclos
            .AsNoTracking()
            .OrderByDescending(c => c.FechaInicio)
            .Select(c => new
            {
                id_ciclo = c.IdCiclo,

                nombre_ciclo = c.Nombre,

                fecha_inicio = c.FechaInicio.ToString("yyyy-MM-dd"),

                fecha_fin = c.FechaFin.ToString("yyyy-MM-dd")

            }).ToListAsync();

        return Ok(ciclos);
    }

    // Datos para registrar un ciclo académico.
    public record CrearCicloBody(
        string Nombre,
        string FechaInicio,
        string FechaFin
    );

    // RF21 y RF31: registrar un ciclo académico (solo encargados).
    // Las solicitudes de reserva solo se aceptan en fechas que
    // pertenezcan a un ciclo (trigger fn_validar_fecha_solicitud).
    [HttpPost("ciclos")]
    public async Task<IActionResult> CrearCiclo(
        [FromBody] CrearCicloBody body)
    {
        if (!await EsEncargadoAutorizado())
        {
            return Forbid();
        }

        var nombre = (body.Nombre ?? "").Trim();

        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 50)
        {
            return BadRequest(new
            {
                error = "El nombre del ciclo es obligatorio y debe tener máximo 50 caracteres."
            });
        }

        if (!DateOnly.TryParseExact(
                body.FechaInicio ?? "",
                "yyyy-MM-dd",
                out var inicio) ||
            !DateOnly.TryParseExact(
                body.FechaFin ?? "",
                "yyyy-MM-dd",
                out var fin))
        {
            return BadRequest(new
            {
                error = "Las fechas del ciclo no son válidas (formato yyyy-MM-dd)."
            });
        }

        if (fin <= inicio)
        {
            return BadRequest(new
            {
                error = "La fecha de finalización debe ser posterior a la fecha de inicio."
            });
        }

        var nombreBusqueda = nombre.ToLower();

        if (await _db.Ciclos.AnyAsync(c =>
                c.Nombre.ToLower() == nombreBusqueda))
        {
            return Conflict(new
            {
                error = "Ya existe un ciclo académico con ese nombre."
            });
        }

        var traslape = await _db.Ciclos
            .AsNoTracking()
            .Where(c => inicio <= c.FechaFin && fin >= c.FechaInicio)
            .Select(c => c.Nombre)
            .FirstOrDefaultAsync();

        if (traslape is not null)
        {
            return Conflict(new
            {
                error = $"Las fechas se traslapan con el ciclo «{traslape}»."
            });
        }

        var ciclo = new CicloModel
        {
            Nombre = nombre,
            FechaInicio = inicio,
            FechaFin = fin
        };

        _db.Ciclos.Add(ciclo);

        _db.Bitacoras.Add(new BitacoraModel
        {
            IdUsuario = UserId,
            Accion = "CREAR_CICLO",
            Entidad = "ciclo",
            IdEntidad = null,
            FechaHora = DateTime.Now
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg)
        {
            return Conflict(new
            {
                error = pg.SqlState == "23505"
                    ? "Ya existe un ciclo académico con ese nombre."
                    : pg.MessageText
            });
        }

        return StatusCode(201, new
        {
            mensaje = "Ciclo académico registrado correctamente.",
            id_ciclo = ciclo.IdCiclo,
            nombre_ciclo = ciclo.Nombre,
            fecha_inicio = ciclo.FechaInicio.ToString("yyyy-MM-dd"),
            fecha_fin = ciclo.FechaFin.ToString("yyyy-MM-dd")
        });
    }

    // Datos para registrar horarios.
    public record CrearHorarioBody(
        int IdEspacio,
        string Asignatura,
        string DocenteTitular,
        int IdCiclo,
        string HoraInicio,
        string HoraFin,
        short[] Dias
    );

    // Datos para modificar un horario individual.
    public record ActualizarHorarioBody(
        string Asignatura,
        string DocenteTitular,
        string HoraInicio,
        string HoraFin,
        short Dia
    );

    // Validar los datos generales del horario.
    private static string? ValidarDatos(
        string asignatura,
        string docente)
    {
        if (string.IsNullOrWhiteSpace(asignatura))
        {
            return "La asignatura es obligatoria.";
        }

        if (asignatura.Trim().Length > 120)
        {
            return "La asignatura no puede superar los 120 caracteres.";
        }

        if (string.IsNullOrWhiteSpace(docente))
        {
            return "El docente titular es obligatorio.";
        }

        if (docente.Trim().Length > 100)
        {
            return "El docente titular no puede superar los 100 caracteres.";
        }

        return null;
    }

    // RF21: registrar horarios institucionales.
    [HttpPost]
    public async Task<IActionResult> Crear(
        [FromBody] CrearHorarioBody body)
    {
        if (!await EsEncargadoAutorizado())
        {
            return Forbid();
        }

        if (body.Dias is null || body.Dias.Length == 0)
        {
            return BadRequest(new
            {
                error = "Selecciona al menos un día."
            });
        }

        if (body.Dias.Any(d => !DiasPorNumero.ContainsKey(d)))
        {
            return BadRequest(new
            {
                error = "Los días permitidos son de lunes a sábado."
            });
        }

        var errorDatos = ValidarDatos(
            body.Asignatura,
            body.DocenteTitular
        );

        if (errorDatos is not null)
        {
            return BadRequest(new
            {
                error = errorDatos
            });
        }

        if (!TimeOnly.TryParse(body.HoraInicio, out var hi) ||
            !TimeOnly.TryParse(body.HoraFin, out var hf))
        {
            return BadRequest(new
            {
                error = "Las horas ingresadas no son válidas."
            });
        }

        if (!EstaDentroDeJornada(hi, hf))
        {
            return BadRequest(new
            {
                error = "El horario debe estar entre 07:00-12:00 o 13:00-16:00."
            });
        }

        // Transacción para evitar registros parciales
        // y reducir conflictos entre operaciones concurrentes.
        await using var transaccion =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable
            );

        try
        {
            var espacio = await _db.Espacios
                .AsNoTracking()
                .FirstOrDefaultAsync(e =>
                    e.IdEspacio == body.IdEspacio
                );

            if (espacio is null)
            {
                return NotFound(new
                {
                    error = "El espacio no existe."
                });
            }

            if (espacio.IdEncargado != UserId)
            {
                return Forbid();
            }

            if (espacio.Estado != "activo")
            {
                return BadRequest(new
                {
                    error = "No se pueden registrar horarios en espacios desactivados."
                });
            }

            var ciclo = await _db.Ciclos
                .AsNoTracking()
                .FirstOrDefaultAsync(c =>
                    c.IdCiclo == body.IdCiclo
                );

            if (ciclo is null)
            {
                return BadRequest(new
                {
                    error = "Debes seleccionar un ciclo académico existente."
                });
            }

            var creados = new List<HorarioInstitucionalModel>();

            foreach (var d in body.Dias.Distinct())
            {
                var diaNombre = DiasPorNumero[d];

                var hayTraslape =
                    await _db.HorariosInstitucionales.AnyAsync(h =>
                        h.IdEspacio == body.IdEspacio &&
                        h.IdCiclo == body.IdCiclo &&
                        h.DiaSemana == diaNombre &&
                        hi < h.HoraFin &&
                        hf > h.HoraInicio
                    );

                if (hayTraslape)
                {
                    return Conflict(new
                    {
                        error = $"Ya existe un horario institucional en {diaNombre} que se traslapa con {hi:HH:mm}-{hf:HH:mm}."
                    });
                }

                creados.Add(new HorarioInstitucionalModel
                {
                    IdCiclo = body.IdCiclo,

                    IdEspacio = body.IdEspacio,

                    DiaSemana = diaNombre,

                    HoraInicio = hi,

                    HoraFin = hf,

                    Asignatura = body.Asignatura.Trim(),

                    DocenteTitular = body.DocenteTitular.Trim()
                });
            }

            _db.HorariosInstitucionales.AddRange(creados);

            await _db.SaveChangesAsync();

            await transaccion.CommitAsync();

            return StatusCode(201, new
            {
                mensaje = "Horarios registrados correctamente.",

                ids_horarios = creados
                    .Select(h => h.IdHorario)
                    .ToList()
            });
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "40001")
        {
            return Conflict(new
            {
                error = "Otra operación modificó los horarios. Intenta nuevamente."
            });
        }
        catch (PostgresException ex)
            when (ex.SqlState == "40001")
        {
            return Conflict(new
            {
                error = "Otra operación modificó los horarios. Intenta nuevamente."
            });
        }
    }

    // RF21: modificar un horario institucional.
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(
        int id,
        [FromBody] ActualizarHorarioBody body)
    {
        if (!await EsEncargadoAutorizado())
        {
            return Forbid();
        }

        var errorDatos = ValidarDatos(
            body.Asignatura,
            body.DocenteTitular
        );

        if (errorDatos is not null)
        {
            return BadRequest(new
            {
                error = errorDatos
            });
        }

        if (!DiasPorNumero.TryGetValue(body.Dia, out var dia))
        {
            return BadRequest(new
            {
                error = "El día seleccionado no es válido."
            });
        }

        if (!TimeOnly.TryParse(body.HoraInicio, out var hi) ||
            !TimeOnly.TryParse(body.HoraFin, out var hf))
        {
            return BadRequest(new
            {
                error = "Las horas ingresadas no son válidas."
            });
        }

        if (!EstaDentroDeJornada(hi, hf))
        {
            return BadRequest(new
            {
                error = "El horario debe estar entre 07:00-12:00 o 13:00-16:00."
            });
        }

        await using var transaccion =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable
            );

        try
        {
            var horario = await _db.HorariosInstitucionales
                .Include(h => h.Espacio)
                .Include(h => h.Ciclo)
                .FirstOrDefaultAsync(h => h.IdHorario == id);

            if (horario is null)
            {
                return NotFound(new
                {
                    error = "El horario institucional no existe."
                });
            }

            if (horario.Espacio is null ||
                horario.Espacio.IdEncargado != UserId)
            {
                return Forbid();
            }

            if (horario.Espacio.Estado != "activo")
            {
                return BadRequest(new
                {
                    error = "El espacio se encuentra desactivado."
                });
            }

            // Conservar el historial de ciclos finalizados.
            if (horario.Ciclo is null ||
                horario.Ciclo.FechaFin <
                    DateOnly.FromDateTime(DateTime.Today))
            {
                return BadRequest(new
                {
                    error = "No se pueden modificar horarios de ciclos finalizados."
                });
            }

            // Excluir el horario que estamos modificando.
            var hayTraslape =
                await _db.HorariosInstitucionales.AnyAsync(h =>
                    h.IdHorario != id &&
                    h.IdEspacio == horario.IdEspacio &&
                    h.IdCiclo == horario.IdCiclo &&
                    h.DiaSemana == dia &&
                    hi < h.HoraFin &&
                    hf > h.HoraInicio
                );

            if (hayTraslape)
            {
                return Conflict(new
                {
                    error = "El nuevo horario se traslapa con otro horario institucional."
                });
            }

            horario.Asignatura = body.Asignatura.Trim();

            horario.DocenteTitular = body.DocenteTitular.Trim();

            horario.DiaSemana = dia;

            horario.HoraInicio = hi;

            horario.HoraFin = hf;

            await _db.SaveChangesAsync();

            await transaccion.CommitAsync();

            return Ok(new
            {
                mensaje = "Horario actualizado correctamente.",

                id_horario = horario.IdHorario,

                id_espacio = horario.IdEspacio,

                id_ciclo = horario.IdCiclo,

                asignatura = horario.Asignatura,

                docente_titular = horario.DocenteTitular,

                dia_semana = horario.DiaSemana,

                hora_inicio = horario.HoraInicio.ToString("HH:mm"),

                hora_fin = horario.HoraFin.ToString("HH:mm")
            });
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "40001")
        {
            return Conflict(new
            {
                error = "Otra operación modificó los horarios. Intenta nuevamente."
            });
        }
        catch (PostgresException ex)
            when (ex.SqlState == "40001")
        {
            return Conflict(new
            {
                error = "Otra operación modificó los horarios. Intenta nuevamente."
            });
        }
    }
}
