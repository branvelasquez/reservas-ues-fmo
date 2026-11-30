using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;

namespace ReservasApi.Controllers;

/// <summary>
/// RF-10: consulta de las notificaciones del usuario autenticado.
/// Solo lectura: las notificaciones se generan al aprobar, rechazar,
/// resolver cambios de horario o cancelar reservas.
/// </summary>
[ApiController]
[Route("api/notificaciones")]
[Authorize]
public class NotificacionesController : ControllerBase
{
    private readonly ReservasDbContext _db;

    public NotificacionesController(ReservasDbContext db)
    {
        _db = db;
    }

    private int UserId =>
        int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id
        ) ? id : 0;

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] int limite = 20)
    {
        if (UserId <= 0)
        {
            return Unauthorized();
        }

        if (limite <= 0 || limite > 100)
        {
            limite = 20;
        }

        var lista = await _db.Notificaciones
            .AsNoTracking()
            .Where(n => n.IdUsuario == UserId)
            .OrderByDescending(n => n.FechaEnvio)
            .ThenByDescending(n => n.IdNotificacion)
            .Take(limite)
            .Select(n => new
            {
                id_notificacion = n.IdNotificacion,
                id_solicitud = n.IdSolicitud,
                tipo = n.Tipo,
                asunto = n.Asunto,
                fecha_envio = n.FechaEnvio.ToString("yyyy-MM-dd HH:mm"),
                estado_envio = n.EstadoEnvio
            })
            .ToListAsync();

        return Ok(lista);
    }
}
