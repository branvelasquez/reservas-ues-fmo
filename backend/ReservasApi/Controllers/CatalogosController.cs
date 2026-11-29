using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;

namespace ReservasApi.Controllers;

[ApiController]
[Route("api/catalogos")]
public class CatalogosController : ControllerBase
{
    private readonly ReservasDbContext _db;

    public CatalogosController(ReservasDbContext db)
    {
        _db = db;
    }

    /// <summary>Lista de carreras (para registro de estudiantes). Coincide con tabla carrera.</summary>
    [HttpGet("carreras")]
    [AllowAnonymous]
    public async Task<IActionResult> Carreras()
    {
        var list = await _db.Carreras
            .OrderBy(c => c.IdCarrera)
            .Select(c => new { idCarrera = c.IdCarrera, nombre = c.Nombre })
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>Lista de áreas académicas (para registro de docentes). Coincide con tabla area_academica.</summary>
    [HttpGet("areas")]
    [AllowAnonymous]
    public async Task<IActionResult> Areas()
    {
        var list = await _db.AreasAcademicas
            .OrderBy(a => a.IdArea)
            .Select(a => new { idArea = a.IdArea, nombre = a.Nombre })
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>Roles del sistema (tabla rol).</summary>
    [HttpGet("roles")]
    [AllowAnonymous]
    public async Task<IActionResult> Roles()
    {
        var list = await _db.Roles
            .OrderBy(r => r.IdRol)
            .Select(r => new { idRol = r.IdRol, nombreRol = r.NombreRol })
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>Diagnóstico rápido de BD para verificar seeds.</summary>
    [HttpGet("health")]
    [AllowAnonymous]
    public async Task<IActionResult> Health()
    {
        try
        {
            var ok = await _db.Database.CanConnectAsync();
            if (!ok) return StatusCode(503, new { ok = false, error = "No hay conexión a PostgreSQL" });

            return Ok(new
            {
                ok = true,
                roles = await _db.Roles.CountAsync(),
                carreras = await _db.Carreras.CountAsync(),
                areas = await _db.AreasAcademicas.CountAsync(),
                usuarios = await _db.Usuarios.CountAsync()
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }
}
