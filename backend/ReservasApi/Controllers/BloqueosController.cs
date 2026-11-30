
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;
using Npgsql;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/bloqueos")]
[Authorize]
public class BloqueosController : ControllerBase
{
    private readonly ReservasDbContext _db;

    public BloqueosController(ReservasDbContext db)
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

    // Consultar los espacios autorizados para cada usuario.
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
            return espacios.Where(e =>
                e.Estado == "activo" &&
                e.Accesos.Any(a =>
                    a.IdCarrera == usuario.IdCarrera &&
                    a.IdCarrera != null
                )
            );
        }

        // Docente.
        if (RoleId == 2)
        {
            return espacios.Where(e =>
                e.Estado == "activo" &&
                e.Accesos.Any(a =>
                    a.IdArea == usuario.IdArea &&
                    a.IdArea != null
                )
            );
        }

        return null;
    }

    // Verificar los permisos del encargado.
    private async Task<bool> EsEncargadoAutorizado()
    {
        if (RoleId != 3 || UserId <= 0)
        {
            return false;
        }

        return await _db.Set<UsuarioModel>()
            .AnyAsync(u =>
                u.IdUsuario == UserId &&
                u.IdRol == 3
            );
    }

    // Consultar bloqueos de espacios autorizados.
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] int? id_espacio,
        [FromQuery] bool incluir_inactivos = false)
    {
        if (id_espacio.HasValue && id_espacio.Value <= 0)
        {
            return BadRequest(new
            {
                error = "El identificador del espacio no es válido."
            });
        }

        var espacios = await ConsultarEspacios();

        if (espacios is null)
        {
            return Forbid();
        }

        if (id_espacio.HasValue)
        {
            var autorizado = await espacios.AnyAsync(
                e => e.IdEspacio == id_espacio.Value
            );

            if (!autorizado)
            {
                return Forbid();
            }
        }

        var consulta = _db.Bloqueos
            .AsNoTracking()
            .Include(b => b.Espacio)
            .Where(b =>
                espacios.Any(e =>
                    e.IdEspacio == b.IdEspacio
                )
            );

        // Los usuarios solicitantes solo consultan
        // bloqueos activos.
        if (!incluir_inactivos || RoleId != 3)
        {
            consulta = consulta.Where(b => b.Activo);
        }

        if (id_espacio.HasValue)
        {
            consulta = consulta.Where(
                b => b.IdEspacio == id_espacio.Value
            );
        }

        var datos = await consulta
            .OrderByDescending(b => b.Inicio)
            .ToListAsync();

        var resultado = datos.Select(b => new
        {
            id_bloqueo = b.IdBloqueo,
            id_espacio = b.IdEspacio,
            nombre_espacio = b.Espacio!.Nombre,
            fecha_inicio = b.Inicio.ToString("yyyy-MM-dd HH:mm"),
            fecha_fin = b.Fin.ToString("yyyy-MM-dd HH:mm"),
            motivo_bloqueo = b.Motivo,
            activo = b.Activo
        });

        return Ok(resultado);
    }

    // Datos necesarios para registrar un bloqueo.
    public record CrearBloqueoDto(
        int IdEspacio,
        string FechaInicio,
        string FechaFin,
        string MotivoBloqueo
    );

    // Registrar un bloqueo temporal.
    [HttpPost]
    public async Task<IActionResult> Crear(
        [FromBody] CrearBloqueoDto body)
    {
        if (!await EsEncargadoAutorizado())
        {
            return Forbid();
        }

        if (body.IdEspacio <= 0)
        {
            return BadRequest(new
            {
                error = "Selecciona un espacio válido."
            });
        }

        string[] formatos =
        {
            "yyyy-MM-ddTHH:mm",
            "yyyy-MM-dd HH:mm",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-dd HH:mm:ss"
        };

        if (!DateTime.TryParseExact(
                body.FechaInicio,
                formatos,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var inicio
            ) ||
            !DateTime.TryParseExact(
                body.FechaFin,
                formatos,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var fin
            ))
        {
            return BadRequest(new
            {
                error = "Las fechas y horas no son válidas."
            });
        }

        if (fin <= inicio)
        {
            return BadRequest(new
            {
                error = "La fecha final debe ser posterior a la inicial."
            });
        }

        if (string.IsNullOrWhiteSpace(body.MotivoBloqueo))
        {
            return BadRequest(new
            {
                error = "El motivo del bloqueo es obligatorio."
            });
        }

        var motivo = body.MotivoBloqueo.Trim();

        if (motivo.Length > 200)
        {
            return BadRequest(new
            {
                error = "El motivo no puede superar los 200 caracteres."
            });
        }

        var espacio = await _db.Espacios
            .AsNoTracking()
            .FirstOrDefaultAsync(e =>
                e.IdEspacio == body.IdEspacio
            );

        if (espacio is null)
        {
            return NotFound(new
            {
                error = "El espacio indicado no existe."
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
                error = "No se puede bloquear un espacio desactivado."
            });
        }

        inicio = DateTime.SpecifyKind(
            inicio,
            DateTimeKind.Unspecified
        );

        fin = DateTime.SpecifyKind(
            fin,
            DateTimeKind.Unspecified
        );

        // Verificar traslapes con bloqueos existentes.
        var conflicto = await _db.Bloqueos.AnyAsync(b =>
            b.IdEspacio == body.IdEspacio &&
            b.Activo &&
            inicio < b.Fin &&
            fin > b.Inicio
        );

        if (conflicto)
        {
            return Conflict(new
            {
                error = "Ya existe un bloqueo activo que coincide con el período seleccionado."
            });
        }

        var bloqueo = new BloqueoModel
        {
            IdEspacio = body.IdEspacio,
            IdCreador = UserId,
            Inicio = inicio,
            Fin = fin,
            Motivo = motivo,
            Activo = true
        };

        _db.Bloqueos.Add(bloqueo);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "23P01")
        {
            return Conflict(new
            {
                error = "El período coincide con otro bloqueo existente."
            });
        }

        return StatusCode(201, new
        {
            mensaje = "Bloqueo registrado correctamente.",
            id_bloqueo = bloqueo.IdBloqueo,
            id_espacio = bloqueo.IdEspacio,
            fecha_inicio = bloqueo.Inicio.ToString("yyyy-MM-dd HH:mm"),
            fecha_fin = bloqueo.Fin.ToString("yyyy-MM-dd HH:mm"),
            motivo_bloqueo = bloqueo.Motivo,
            activo = bloqueo.Activo
        });
    }

    // Desactivar un bloqueo sin eliminar su registro.
    [HttpPatch("{id:int}/desactivar")]
    public async Task<IActionResult> Desactivar(int id)
    {
        if (!await EsEncargadoAutorizado())
        {
            return Forbid();
        }

        if (id <= 0)
        {
            return BadRequest(new
            {
                error = "El identificador del bloqueo no es válido."
            });
        }

        var bloqueo = await _db.Bloqueos
            .Include(b => b.Espacio)
            .FirstOrDefaultAsync(b =>
                b.IdBloqueo == id
            );

        if (bloqueo is null)
        {
            return NotFound(new
            {
                error = "El bloqueo no existe."
            });
        }

        if (bloqueo.Espacio is null ||
            bloqueo.Espacio.IdEncargado != UserId)
        {
            return Forbid();
        }

        if (!bloqueo.Activo)
        {
            return BadRequest(new
            {
                error = "El bloqueo ya está desactivado."
            });
        }

        bloqueo.Activo = false;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            mensaje = "Bloqueo desactivado correctamente.",
            id_bloqueo = bloqueo.IdBloqueo,
            id_espacio = bloqueo.IdEspacio,
            activo = bloqueo.Activo
        });
    }
}
