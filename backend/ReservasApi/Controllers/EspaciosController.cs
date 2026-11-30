
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;
using Npgsql;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/espacios")]
[Authorize]
public class EspaciosController : ControllerBase
{

    private readonly ReservasDbContext _db;

    public EspaciosController(ReservasDbContext db)
    {

        _db = db;

    }

    // Obtener la identidad del usuario autenticado.
    private int UserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id
        ) ? id : 0;

    // Obtener el rol del usuario autenticado.
    private short RoleId =>
        short.TryParse(
            User.FindFirstValue(ClaimTypes.Role),
            out var rol
        ) ? rol : (short)0;

    // Datos permitidos para modificar un espacio.
    public class ActualizarEspacioDto
    {

        public string Nombre { get; set; } = string.Empty;

        public string Ubicacion { get; set; } = string.Empty;

        public int Capacidad { get; set; }

    }

    // Datos para cambiar el estado de un espacio.
    public class EstadoEspacioDto
    {

        public string Estado { get; set; } = string.Empty;

    }

    // Datos para registrar o modificar un equipo.
    public class EquipoDto
    {

        public string Nombre { get; set; } = string.Empty;

        public string Estado { get; set; } = "disponible";

    }

    // Validar que el usuario sea un encargado autorizado.
    private async Task<bool> EsEncargadoAutorizado()
    {

        if (RoleId != 3 || UserId <= 0)
        {

            return false;

        }

        return await _db.Usuarios.AnyAsync(

            u => u.IdUsuario == UserId &&
                 u.IdRol == 3

        );

    }

    // Obtener únicamente los espacios permitidos.
    private async Task<IQueryable<EspacioModel>?> ConsultarEspacios()
    {

        var usuario = await _db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.IdUsuario == UserId
            );

        if (usuario is null || usuario.IdRol != RoleId)
        {

            return null;

        }

        var consulta = _db.Espacios.AsNoTracking();

        // El encargado puede consultar espacios activos
        // y desactivados que tenga asignados.
        if (RoleId == 3)
        {

            return consulta.Where(
                e => e.IdEncargado == UserId
            );

        }

        // Estudiantes y docentes solo consultan espacios activos.
        consulta = consulta.Where(
            e => e.Estado == "activo"
        );

        if (RoleId == 1 && usuario.IdCarrera.HasValue)
        {

            var idsPermitidos = _db.AccesosEspacio
                .AsNoTracking()
                .Where(
                    a => a.IdCarrera == usuario.IdCarrera.Value
                )
                .Select(a => a.IdEspacio);

            return consulta.Where(
                e => idsPermitidos.Contains(e.IdEspacio)
            );

        }

        if (RoleId == 2 && usuario.IdArea.HasValue)
        {

            var idsPermitidos = _db.AccesosEspacio
                .AsNoTracking()
                .Where(
                    a => a.IdArea == usuario.IdArea.Value
                )
                .Select(a => a.IdEspacio);

            return consulta.Where(
                e => idsPermitidos.Contains(e.IdEspacio)
            );

        }

        return null;

    }

    // RF06, RF12 y RF25.
    // Consultar espacios según el perfil del usuario.
    [HttpGet]
    public async Task<IActionResult> GetAll(

        [FromQuery] string? busqueda,

        [FromQuery] string? tipo,

        [FromQuery] bool filtrarPorPerfil = true

    )
    {

        var consulta = await ConsultarEspacios();

        if (consulta is null)
        {

            return Forbid();

        }

        // El filtrado por perfil siempre es obligatorio.
        // Se conserva el parámetro por compatibilidad.

        if (
            !string.IsNullOrWhiteSpace(tipo) &&
            tipo.Trim().ToLower() != "todos"
        )
        {

            var tipoBusqueda = tipo.Trim().ToLower();

            consulta = consulta.Where(

                e => e.Tipo.ToLower().Contains(tipoBusqueda)

            );

        }

        if (!string.IsNullOrWhiteSpace(busqueda))
        {

            var texto = busqueda.Trim().ToLower();

            consulta = consulta.Where(

                e => e.Nombre.ToLower().Contains(texto) ||

                e.Ubicacion.ToLower().Contains(texto)

            );

        }

        var espacios = await consulta
            .OrderBy(e => e.Nombre)
            .Select(e => new
            {

                id_espacio = e.IdEspacio,

                nombre_espacio = e.Nombre,

                ubicacion_espacio = e.Ubicacion,

                capacidad_espacio = e.Capacidad,

                activo = e.Estado == "activo",

                estado = e.Estado,

                nombre_tipo = e.Tipo,

                encargado = e.Encargado != null
                    ? e.Encargado.Nombre
                    : null,

                total_equipos = e.Equipos.Count(),

                equipos_disponibles = e.Equipos.Count(
                    equipo => equipo.Estado == "disponible"
                )

            })
            .ToListAsync();

        return Ok(espacios);

    }

    // RF12: Consultar los detalles de un espacio.
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {

        var consulta = await ConsultarEspacios();

        if (consulta is null)
        {

            return Forbid();

        }

        var espacio = await consulta
            .Where(e => e.IdEspacio == id)
            .Select(e => new
            {

                id_espacio = e.IdEspacio,

                nombre_espacio = e.Nombre,

                ubicacion_espacio = e.Ubicacion,

                capacidad_espacio = e.Capacidad,

                nombre_tipo = e.Tipo,

                estado = e.Estado,

                activo = e.Estado == "activo",

                encargado = e.Encargado != null
                    ? e.Encargado.Nombre
                    : null,

                equipos = e.Equipos
                    .OrderBy(equipo => equipo.Nombre)
                    .Select(equipo => new
                    {

                        id_equipo = equipo.IdEquipo,

                        id_espacio = equipo.IdEspacio,

                        nombre = equipo.Nombre,

                        estado = equipo.Estado

                    })
                    .ToList()

            })
            .FirstOrDefaultAsync();

        if (espacio is null)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no autorizado"

            });

        }

        return Ok(espacio);

    }

    // RF12: Modificar la información de un espacio.
    [HttpPut("{id:int}")]
    public async Task<IActionResult> ActualizarEspacio(

        int id,

        [FromBody] ActualizarEspacioDto datos

    )
    {

        if (!await EsEncargadoAutorizado())
        {

            return Forbid();

        }

        var espacio = await _db.Espacios
            .FirstOrDefaultAsync(

                e => e.IdEspacio == id &&
                     e.IdEncargado == UserId

            );

        if (espacio is null)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no asignado al encargado"

            });

        }

        var nombre = (datos.Nombre ?? "").Trim();

        var ubicacion = (datos.Ubicacion ?? "").Trim();

        if (string.IsNullOrWhiteSpace(nombre))
        {

            return BadRequest(new
            {

                error = "El nombre del espacio es obligatorio"

            });

        }

        if (nombre.Length > 100)
        {

            return BadRequest(new
            {

                error = "El nombre no puede superar los 100 caracteres"

            });

        }

        if (
            string.IsNullOrWhiteSpace(ubicacion) ||
            ubicacion.Length > 150
        )
        {

            return BadRequest(new
            {

                error = "La ubicación es obligatoria y debe tener máximo 150 caracteres"

            });

        }

        if (datos.Capacidad <= 0)
        {

            return BadRequest(new
            {

                error = "La capacidad debe ser mayor que cero"

            });

        }

        // Evitar nombres duplicados.
        var nombreBusqueda = nombre.ToLower();

        var nombreExiste = await _db.Espacios.AnyAsync(

            e => e.IdEspacio != id &&
                 e.Nombre.ToLower() == nombreBusqueda

        );

        if (nombreExiste)
        {

            return Conflict(new
            {

                error = "Ya existe un espacio con ese nombre"

            });

        }

        espacio.Nombre = nombre;

        espacio.Ubicacion = ubicacion;

        espacio.Capacidad = datos.Capacidad;

        try
        {

            await _db.SaveChangesAsync();

        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "23505")
        {

            return Conflict(new
            {

                error = "Ya existe un espacio con ese nombre"

            });

        }

        return Ok(new
        {

            mensaje = "Espacio actualizado correctamente",

            id_espacio = espacio.IdEspacio,

            nombre_espacio = espacio.Nombre,

            ubicacion_espacio = espacio.Ubicacion,

            capacidad_espacio = espacio.Capacidad,

            estado = espacio.Estado

        });

    }

    // RF12: Activar o desactivar un espacio.
    [HttpPatch("{id:int}/estado")]
    public async Task<IActionResult> CambiarEstado(

        int id,

        [FromBody] EstadoEspacioDto datos

    )
    {

        if (!await EsEncargadoAutorizado())
        {

            return Forbid();

        }

        var espacio = await _db.Espacios
            .FirstOrDefaultAsync(

                e => e.IdEspacio == id &&
                     e.IdEncargado == UserId

            );

        if (espacio is null)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no asignado al encargado"

            });

        }

        var estado = (datos.Estado ?? "")
            .Trim()
            .ToLower();

        if (
            estado != "activo" &&
            estado != "desactivado"
        )
        {

            return BadRequest(new
            {

                error = "El estado debe ser activo o desactivado"

            });

        }

        espacio.Estado = estado;

        await _db.SaveChangesAsync();

        return Ok(new
        {

            mensaje = "Estado del espacio actualizado correctamente",

            id_espacio = espacio.IdEspacio,

            estado = espacio.Estado,

            activo = espacio.Estado == "activo"

        });

    }

    // RF12: Consultar los equipos de un espacio.
    [HttpGet("{id:int}/equipos")]
    public async Task<IActionResult> ConsultarEquipos(int id)
    {

        var consulta = await ConsultarEspacios();

        if (consulta is null)
        {

            return Forbid();

        }

        var autorizado = await consulta.AnyAsync(

            e => e.IdEspacio == id

        );

        if (!autorizado)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no autorizado"

            });

        }

        var equipos = await _db.Set<EquipoModel>()
            .AsNoTracking()
            .Where(e => e.IdEspacio == id)
            .OrderBy(e => e.Nombre)
            .Select(e => new
            {

                id_equipo = e.IdEquipo,

                id_espacio = e.IdEspacio,

                nombre = e.Nombre,

                estado = e.Estado

            })
            .ToListAsync();

        return Ok(equipos);

    }

    // Validar los datos de un equipo.
    private string ValidarEquipo(EquipoDto datos)
    {

        var nombre = (datos.Nombre ?? "").Trim();

        var estado = (datos.Estado ?? "")
            .Trim()
            .ToLower();

        if (string.IsNullOrWhiteSpace(nombre))
        {

            return "El nombre del equipo es obligatorio";

        }

        if (nombre.Length > 100)
        {

            return "El nombre no puede superar los 100 caracteres";

        }

        if (
            estado != "disponible" &&
            estado != "danado" &&
            estado != "fuera_de_servicio"
        )
        {

            return "El estado del equipo no es válido";

        }

        return string.Empty;

    }

    // RF12: Registrar un equipo.
    [HttpPost("{id:int}/equipos")]
    public async Task<IActionResult> RegistrarEquipo(

        int id,

        [FromBody] EquipoDto datos

    )
    {

        if (!await EsEncargadoAutorizado())
        {

            return Forbid();

        }

        var espacio = await _db.Espacios.AnyAsync(

            e => e.IdEspacio == id &&
                 e.IdEncargado == UserId

        );

        if (!espacio)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no asignado al encargado"

            });

        }

        var error = ValidarEquipo(datos);

        if (!string.IsNullOrEmpty(error))
        {

            return BadRequest(new
            {

                error

            });

        }

        var nombre = datos.Nombre.Trim();

        var nombreBusqueda = nombre.ToLower();

        var existe = await _db.Set<EquipoModel>().AnyAsync(

            e => e.IdEspacio == id &&
                 e.Nombre.ToLower() == nombreBusqueda

        );

        if (existe)
        {

            return Conflict(new
            {

                error = "Ya existe un equipo con ese nombre en el espacio"

            });

        }

        var equipo = new EquipoModel
        {

            IdEspacio = id,

            Nombre = nombre,

            Estado = datos.Estado.Trim().ToLower()

        };

        _db.Set<EquipoModel>().Add(equipo);

        try
        {

            await _db.SaveChangesAsync();

        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "23505")
        {

            return Conflict(new
            {

                error = "Ya existe un equipo con ese nombre en el espacio"

            });

        }

        return StatusCode(201, new
        {

            mensaje = "Equipo registrado correctamente",

            id_equipo = equipo.IdEquipo,

            id_espacio = equipo.IdEspacio,

            nombre = equipo.Nombre,

            estado = equipo.Estado

        });

    }

    // RF12: Modificar un equipo existente.
    [HttpPut("{id:int}/equipos/{idEquipo:int}")]
    public async Task<IActionResult> ActualizarEquipo(

        int id,

        int idEquipo,

        [FromBody] EquipoDto datos

    )
    {

        if (!await EsEncargadoAutorizado())
        {

            return Forbid();

        }

        var espacio = await _db.Espacios.AnyAsync(

            e => e.IdEspacio == id &&
                 e.IdEncargado == UserId

        );

        if (!espacio)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no asignado al encargado"

            });

        }

        var equipo = await _db.Set<EquipoModel>()
            .FirstOrDefaultAsync(

                e => e.IdEquipo == idEquipo &&
                     e.IdEspacio == id

            );

        if (equipo is null)
        {

            return NotFound(new
            {

                error = "Equipo no encontrado en el espacio"

            });

        }

        var error = ValidarEquipo(datos);

        if (!string.IsNullOrEmpty(error))
        {

            return BadRequest(new
            {

                error

            });

        }

        var nombre = datos.Nombre.Trim();

        var nombreBusqueda = nombre.ToLower();

        var existe = await _db.Set<EquipoModel>().AnyAsync(

            e => e.IdEspacio == id &&
                 e.IdEquipo != idEquipo &&
                 e.Nombre.ToLower() == nombreBusqueda

        );

        if (existe)
        {

            return Conflict(new
            {

                error = "Ya existe otro equipo con ese nombre en el espacio"

            });

        }

        equipo.Nombre = nombre;

        equipo.Estado = datos.Estado.Trim().ToLower();

        try
        {

            await _db.SaveChangesAsync();

        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == "23505")
        {

            return Conflict(new
            {

                error = "Ya existe otro equipo con ese nombre en el espacio"

            });

        }

        return Ok(new
        {

            mensaje = "Equipo actualizado correctamente",

            id_equipo = equipo.IdEquipo,

            id_espacio = equipo.IdEspacio,

            nombre = equipo.Nombre,

            estado = equipo.Estado

        });

    }

    // RF12: Eliminar un equipo registrado por error.
    // No se elimina si tiene incidencias, para conservar el historial (RNF-07).
    [HttpDelete("{id:int}/equipos/{idEquipo:int}")]
    public async Task<IActionResult> EliminarEquipo(int id, int idEquipo)
    {

        if (!await EsEncargadoAutorizado())
        {

            return Forbid();

        }

        var espacioAsignado = await _db.Espacios.AnyAsync(

            e => e.IdEspacio == id &&
                 e.IdEncargado == UserId

        );

        if (!espacioAsignado)
        {

            return NotFound(new
            {

                error = "Espacio no encontrado o no asignado al encargado"

            });

        }

        var equipo = await _db.Set<EquipoModel>()
            .FirstOrDefaultAsync(

                e => e.IdEquipo == idEquipo &&
                     e.IdEspacio == id

            );

        if (equipo is null)
        {

            return NotFound(new
            {

                error = "Equipo no encontrado en el espacio"

            });

        }

        var tieneIncidencias = await _db.Incidencias.AnyAsync(

            i => i.IdEquipo == idEquipo

        );

        if (tieneIncidencias)
        {

            return Conflict(new
            {

                error = "El equipo tiene incidencias registradas. Cambie su estado en lugar de eliminarlo."

            });

        }

        _db.Set<EquipoModel>().Remove(equipo);

        _db.Bitacoras.Add(new BitacoraModel
        {

            IdUsuario = UserId,

            Accion = "ELIMINAR_EQUIPO",

            Entidad = "equipo",

            IdEntidad = idEquipo,

            FechaHora = DateTime.Now

        });

        await _db.SaveChangesAsync();

        return NoContent();

    }

}
