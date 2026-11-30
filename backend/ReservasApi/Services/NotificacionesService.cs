using Microsoft.EntityFrameworkCore;
using ReservasApi.Data;
using ReservasApi.Models;

namespace ReservasApi.Services;

/// <summary>
/// RF-10: registra las notificaciones en la tabla notificacion y
/// las envía por correo cuando hay SMTP configurado.
/// Sin SMTP, la notificación queda disponible en el panel del usuario
/// (GET /api/notificaciones) y se muestra en la consola del backend.
/// Un fallo al notificar nunca revierte la operación principal.
/// </summary>
public class NotificacionesService
{
    private readonly ReservasDbContext _db;
    private readonly IEmailService _email;
    private readonly ILogger<NotificacionesService> _log;

    public NotificacionesService(
        ReservasDbContext db,
        IEmailService email,
        ILogger<NotificacionesService> log)
    {
        _db = db;
        _email = email;
        _log = log;
    }

    public async Task NotificarAsync(
        int idUsuario,
        int? idSolicitud,
        string tipo,
        string asunto,
        string detalle)
    {
        try
        {
            var usuario = await _db.Usuarios
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

            if (usuario is null)
            {
                return;
            }

            var enviado = await _email.EnviarNotificacionAsync(
                usuario.CorreoInstitucional,
                usuario.Nombre,
                asunto,
                detalle);

            _db.Notificaciones.Add(new NotificacionModel
            {
                IdUsuario = idUsuario,
                IdSolicitud = idSolicitud,
                Tipo = tipo,
                Asunto = asunto.Length > 150 ? asunto[..150] : asunto,
                FechaEnvio = DateTime.Now,
                EstadoEnvio = enviado ? "enviada" : "fallida"
            });

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "No se pudo registrar la notificación para el usuario {Usuario}", idUsuario);
        }
    }
}
