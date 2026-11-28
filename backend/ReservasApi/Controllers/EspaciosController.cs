using System.Security.Claims; //necesario para leer identidad y rol del usuario autentificado req 25, rn 11 y rn 12
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/espacios")]
[Authorize] //requiere sesión iniciada para consultar espacio req nf 3
public class EspaciosController : ControllerBase
{
    private readonly ReservasDbContext _db;
    public EspaciosController(ReservasDbContext db) 
    {
        _db = db;
    }
    //helpers de sesión para filtrar espacios por rol, carrera, área o encargatura req 25, rn 11 y rn 12
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private short RoleId => short.Parse(User.FindFirstValue(ClaimTypes.Role) ?? "0");
    
    [HttpGet]
    //req 6, 12 y 25, consulta espacios activos con filtros de tipo y búsqueda
    public async Task<IActionResult> GetAll([FromQuery] string? busqueda, [FromQuery] string? tipo, [FromBody] bool filtrarPorPerfil = false)
    {
        //req 12 solo se listan espacios en estado "activo" para consulta y solicitud
        var q = _db.Espacios.AsNoTracking().Include(e => e.Encargado).Where(e => e.Estado == "activo");


        //restriccion de perfil academico o espacio asignado req 25, rn 11 y 12
        //se aplica automáticamente si filtrarPorPerfil = true o si el usuario es encargado (rol 3)
        var usuario = await _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == UserId);
        if (usuario is not null && (filtrarPorPerfil || RoleId == 3))
        {
            if (RoleId == 3)
            {
                //encargado solo consulta los espacios bajo su responsabilidad req 1, 12 y rn 12
                q = q.Where(e => e.IdEncargado == UserId);
            }
            else if (RoleId == 1 && usuario.IdCarrera.HasValue)
            {
                // [RF-25] [RN-11] Estudiante solo consulta espacios habilitados para su carrera
                var idsPermitidos = _db.AccesosEspacio.AsNoTracking().Where(a => a.IdCarrera == usuario.IdCarrera.Value).Select(a => a.IdEspacio);
                q = q.Where(e => idsPermitidos.Contains(e.IdEspacio));
            }
            else if (RoleId == 2 && usuario.IdArea.HasValue)
            {
                //Docente solo consulta espacios habilitados para su área académica req 25 y rn 11
                var idsPermitidos = _db.AccesosEspacio.AsNoTracking().Where(a => a.IdArea == usuario.IdArea.Value).Select(a => a.IdEspacio);
                q = q.Where(e => idsPermitidos.Contains(e.IdEspacio));
            }
        }


        //req 6 filtro por tipo de espacio (laboratorio / aula de computo)
        if (!string.IsNullOrWhiteSpace(tipo) && tipo != "Todos")
        {
            q = q.Where(e => e.Tipo.Contains(tipo));
        }
        //filtro por nombre o ubicación del espacio
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            var b = busqueda.ToLower();
            q = q.Where(e => e.Nombre.ToLower().Contains(b) || e.Ubicacion.ToLower().Contains(b));
        }
        //req 6 y 12 proyecta capacidad, ubicacion, estado y encargado del espacio
        var list = await q.OrderBy(e => e.Nombre).Select(e => new
        {
            id_espacio = e.IdEspacio,
            nombre_espacio = e.Nombre,
            ubicacion_espacio = e.Ubicacion,
            capacidad_espacio = e.Capacidad,
            activo = e.Estado == "activo",
            nombre_tipo = e.Tipo,
            encargado = e.Encargado != null ? e.Encargado.Nombre : null
        }).ToListAsync();

        return Ok(list);
    }
}
